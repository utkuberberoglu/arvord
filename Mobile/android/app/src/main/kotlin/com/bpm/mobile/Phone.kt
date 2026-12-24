package com.bpm.mobile

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import io.flutter.plugin.common.BinaryMessenger
import io.flutter.plugin.common.MethodChannel

/**
 * The phone's own settings the app needs (the channel "bpm/phone", lib/phone.dart): this app's page in Settings (a
 * permission the person refused is given back there), and on Android 12+ the "Nearby devices" permission a Bluetooth
 * headset needs in a meeting. Our own few lines instead of a permissions package.
 */
object Phone {
    private const val BLUETOOTH_REQUEST = 7301

    fun attach(activity: Activity, messenger: BinaryMessenger) {
        MethodChannel(messenger, "bpm/phone").setMethodCallHandler { call, result ->
            when (call.method) {
                "openSettings" -> {
                    activity.startActivity(
                        Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", activity.packageName, null))
                            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                    )
                    result.success(null)
                }
                "askBluetooth" -> {
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S &&
                        activity.checkSelfPermission(Manifest.permission.BLUETOOTH_CONNECT) != PackageManager.PERMISSION_GRANTED
                    ) {
                        activity.requestPermissions(arrayOf(Manifest.permission.BLUETOOTH_CONNECT), BLUETOOTH_REQUEST)
                    }
                    result.success(null)
                }
                else -> result.notImplemented()
            }
        }
    }
}
