package com.bpm.mobile

import android.Manifest
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.PackageManager
import android.content.pm.ServiceInfo
import android.graphics.drawable.Icon
import android.os.Build
import android.os.IBinder
import android.os.PowerManager
import java.util.concurrent.TimeUnit

/**
 * Keeps a meeting going while the app is in the background (MeetingCall starts and stops it): a foreground service with
 * an ongoing, silent notification in its own channel, "Ongoing meeting" (EXPERIENCE.md §14) - the meeting's place and
 * time, Mute / Unmute and Leave. It runs for the microphone when the person allowed it (otherwise only for the sound
 * they hear), and for a shared screen while it is shared. A partial wake lock keeps the meeting's audio and network
 * going with the screen off; it ends with the service.
 */
class MeetingCallService : Service() {
    private var wakeLock: PowerManager.WakeLock? = null
    private val startedAt = System.currentTimeMillis()

    // The foreground service types it runs with now (0 before the first start, and always before Android 11).
    private var held = 0

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        MeetingCall.service = this
        val power = getSystemService(POWER_SERVICE) as PowerManager
        wakeLock = power.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "bpm:meeting").apply {
            setReferenceCounted(false)
            acquire(MAX_MEETING)
        }
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_MUTE -> MeetingCall.fromNotification("toggleMute")
            ACTION_LEAVE -> MeetingCall.fromNotification("leave")
            else -> show()
        }
        return START_NOT_STICKY
    }

    override fun onDestroy() {
        wakeLock?.release()
        wakeLock = null
        if (MeetingCall.service === this) MeetingCall.service = null
        super.onDestroy()
    }

    /**
     * In the foreground for what the meeting uses now (false: Android did not allow it). When it does not, the service
     * keeps what it had - or, at the start, runs for the sound alone - since a started service that never comes to the
     * foreground takes the app down; with not even that, it stops.
     */
    fun show(): Boolean {
        val wanted = types()
        if (foreground(wanted)) {
            held = wanted
            return true
        }
        if (held == 0 && Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) held = ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK
        if (!foreground(held)) stopSelf()
        return false
    }

    private fun foreground(types: Int): Boolean = try {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            startForeground(NOTIFICATION, notification(), types)
        } else {
            startForeground(NOTIFICATION, notification())
        }
        true
    } catch (refused: Exception) {
        false
    }

    /** The notification again (Mute became Unmute). */
    fun redraw() {
        getSystemService(NotificationManager::class.java).notify(NOTIFICATION, notification())
    }

    private fun types(): Int {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return 0
        var types = 0
        if (checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED) {
            types = types or ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE
        }
        if (MeetingCall.sharing) types = types or ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION
        return if (types == 0) ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK else types
    }

    private fun notification(): Notification {
        val builder = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(CHANNEL, MeetingCall.channelName, NotificationManager.IMPORTANCE_LOW)
            channel.setShowBadge(false)
            getSystemService(NotificationManager::class.java).createNotificationChannel(channel)
            Notification.Builder(this, CHANNEL)
        } else {
            @Suppress("DEPRECATION")
            Notification.Builder(this)
        }
        builder
            .setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(MeetingCall.title)
            .setContentText(MeetingCall.text)
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .setCategory(Notification.CATEGORY_CALL)
            .setWhen(startedAt)
            .setShowWhen(true)
            .setUsesChronometer(true)
            .addAction(action(if (MeetingCall.muted) MeetingCall.unmuteLabel else MeetingCall.muteLabel, ACTION_MUTE))
            .addAction(action(MeetingCall.leaveLabel, ACTION_LEAVE))
        openApp()?.let { builder.setContentIntent(it) }
        return builder.build()
    }

    // A tap brings the app back to the meeting (the activity is single top: nothing restarts).
    private fun openApp(): PendingIntent? {
        val launch = packageManager.getLaunchIntentForPackage(packageName) ?: return null
        launch.addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP)
        return PendingIntent.getActivity(this, 0, launch, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    }

    private fun action(label: String, name: String): Notification.Action {
        val intent = Intent(this, MeetingCallService::class.java).setAction(name)
        val pending = PendingIntent.getService(this, name.hashCode(), intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        return Notification.Action.Builder(Icon.createWithResource(this, R.drawable.ic_notification), label, pending).build()
    }

    private companion object {
        const val CHANNEL = "meeting"
        const val NOTIFICATION = 7301
        const val ACTION_MUTE = "com.bpm.mobile.meeting.MUTE"
        const val ACTION_LEAVE = "com.bpm.mobile.meeting.LEAVE"

        // The wake lock lets go by itself after this, whatever happens to the meeting.
        val MAX_MEETING = TimeUnit.HOURS.toMillis(12)
    }
}
