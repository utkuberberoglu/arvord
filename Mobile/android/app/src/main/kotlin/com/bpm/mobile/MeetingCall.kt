package com.bpm.mobile

import android.app.PictureInPictureParams
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.util.Rational
import androidx.activity.ComponentActivity
import androidx.annotation.RequiresApi
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import io.flutter.plugin.common.BinaryMessenger
import io.flutter.plugin.common.MethodCall
import io.flutter.plugin.common.MethodChannel
import java.lang.ref.WeakReference

/**
 * A meeting's side on Android - the app's channel "bpm/meeting" (lib/meetings/meeting_call.dart). It starts and stops
 * the foreground service that keeps a meeting going while the app is in the background (MeetingCallService), hands its
 * notification's Mute and Leave back to the app, and shrinks the meeting into picture-in-picture when the person leaves
 * the app. What the notification says comes from the app (its texts live in meetings_strings.dart); this side only holds
 * it for the service.
 */
object MeetingCall {
    private const val CHANNEL = "bpm/meeting"

    private var channel: MethodChannel? = null
    private var activity = WeakReference<ComponentActivity>(null)
    private var context: Context? = null

    /** Picture-in-picture is wanted now: the person is on a meeting's stage. */
    private var pictureInPicture = false

    // The notification as the app last said it; the service reads it each time it draws.
    var title = ""
    var text = ""
    var channelName = ""
    var muteLabel = ""
    var unmuteLabel = ""
    var leaveLabel = ""
    var muted = false

    /** The person shares their screen: the service then runs for it too (Android 10+ captures only in one). */
    var sharing = false

    /** The running service, while there is one. */
    var service: MeetingCallService? = null

    fun attach(activity: ComponentActivity, messenger: BinaryMessenger) {
        this.activity = WeakReference(activity)
        context = activity.applicationContext
        channel = MethodChannel(messenger, CHANNEL).apply {
            setMethodCallHandler { call, result -> handle(call, result) }
        }
        activity.addOnPictureInPictureModeChangedListener { info ->
            channel?.invokeMethod("pictureInPicture", info.isInPictureInPictureMode)
        }
        // The app's engine goes with its activity: so does a meeting the app can no longer end itself.
        activity.lifecycle.addObserver(LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_DESTROY && this.activity.get() === activity) {
                stop()
                channel = null
            }
        })
    }

    /** The person leaves the app (home, recents): before Android 12 the meeting enters picture-in-picture here. */
    fun leavingApp() {
        if (pictureInPicture && Build.VERSION.SDK_INT < Build.VERSION_CODES.S) enter()
    }

    /** The notification's Mute or Leave; with no app to hear it, the meeting has ended already. */
    fun fromNotification(action: String) {
        val heard = channel
        if (heard == null) stop() else heard.invokeMethod("action", action)
    }

    private fun handle(call: MethodCall, result: MethodChannel.Result) {
        when (call.method) {
            "start" -> start(call, result)
            "update" -> {
                muted = call.argument<Boolean>("muted") ?: muted
                service?.redraw()
                result.success(null)
            }
            "share" -> share(call.argument<Boolean>("on") ?: false, result)
            "stop" -> {
                stop()
                result.success(null)
            }
            "canPictureInPicture" -> result.success(canPictureInPicture())
            "pictureInPicture" -> {
                allow(call.argument<Boolean>("allowed") ?: false)
                result.success(null)
            }
            "enterPictureInPicture" -> result.success(enter())
            else -> result.notImplemented()
        }
    }

    private fun start(call: MethodCall, result: MethodChannel.Result) {
        val context = context ?: return result.error("start", "No activity", null)
        title = call.argument<String>("title") ?: ""
        text = call.argument<String>("text") ?: ""
        channelName = call.argument<String>("channel") ?: ""
        muteLabel = call.argument<String>("mute") ?: ""
        unmuteLabel = call.argument<String>("unmute") ?: ""
        leaveLabel = call.argument<String>("leave") ?: ""
        muted = call.argument<Boolean>("muted") ?: false
        sharing = false
        val intent = Intent(context, MeetingCallService::class.java)
        try {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) context.startForegroundService(intent) else context.startService(intent)
            result.success(null)
        } catch (error: Exception) {
            result.error("start", error.message, null)
        }
    }

    // Before a screen is captured the service must run for it; after, it goes back to the microphone alone.
    private fun share(on: Boolean, result: MethodChannel.Result) {
        val running = service ?: return result.success(false)
        sharing = on
        result.success(running.show())
    }

    private fun stop() {
        allow(false)
        sharing = false
        val context = context ?: return
        context.stopService(Intent(context, MeetingCallService::class.java))
    }

    private fun canPictureInPicture(): Boolean {
        val activity = activity.get() ?: return false
        return Build.VERSION.SDK_INT >= Build.VERSION_CODES.O &&
            activity.packageManager.hasSystemFeature(PackageManager.FEATURE_PICTURE_IN_PICTURE)
    }

    // Android 12+ enters picture-in-picture by itself when the person leaves the app - only while it is allowed.
    private fun allow(allowed: Boolean) {
        pictureInPicture = allowed
        val activity = activity.get() ?: return
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O || !canPictureInPicture()) return
        try {
            activity.setPictureInPictureParams(params(allowed))
        } catch (ignored: Exception) {
            // the activity is going away
        }
    }

    private fun enter(): Boolean {
        val activity = activity.get() ?: return false
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O || !canPictureInPicture()) return false
        return try {
            activity.enterPictureInPictureMode(params(pictureInPicture))
        } catch (ignored: Exception) {
            false
        }
    }

    // A 16:9 window like the stage's large tile.
    @RequiresApi(Build.VERSION_CODES.O)
    private fun params(autoEnter: Boolean): PictureInPictureParams {
        val builder = PictureInPictureParams.Builder().setAspectRatio(Rational(16, 9))
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) builder.setAutoEnterEnabled(autoEnter)
        return builder.build()
    }
}
