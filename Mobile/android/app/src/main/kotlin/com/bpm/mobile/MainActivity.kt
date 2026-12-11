package com.bpm.mobile

import io.flutter.embedding.android.FlutterFragmentActivity
import io.flutter.embedding.engine.FlutterEngine

// A fragment activity: the biometric lock (local_auth) needs one.
class MainActivity : FlutterFragmentActivity() {
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MeetingCall.attach(this, flutterEngine.dartExecutor.binaryMessenger)
        Phone.attach(this, flutterEngine.dartExecutor.binaryMessenger)
    }

    // Leaving the app during a meeting shrinks it into picture-in-picture (Android 12+ does it by itself).
    override fun onUserLeaveHint() {
        super.onUserLeaveHint()
        MeetingCall.leavingApp()
    }
}
