import groovy.json.JsonSlurper
import java.util.Properties

plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// The company the app is built for: assets/company.json, which release/build-mobile writes from Mobile/company/ in a
// temporary copy (the product's files never change). A plain run builds the example company.
@Suppress("UNCHECKED_CAST")
val company = JsonSlurper().parse(file("../../assets/company.json")) as Map<String, Any?>
fun companyText(key: String, fallback: String) = (company[key] as String?)?.takeIf { it.isNotBlank() } ?: fallback

// The company's upload key: a key.properties path given by the build script (never in the repo); without it the build
// is signed with the debug key - a test APK only.
val signingFile = (findProperty("bpmKeyProperties") as String?)?.let { file(it) }?.takeIf { it.exists() }
val signing = signingFile?.let { f -> Properties().apply { f.inputStream().use { load(it) } } }

android {
    namespace = "com.bpm.mobile"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
        // flutter_local_notifications uses java.time on older Androids.
        isCoreLibraryDesugaringEnabled = true
    }

    defaultConfig {
        applicationId = companyText("androidApplicationId", "com.example.bpm")
        minSdk = maxOf(24, flutter.minSdkVersion)
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
        manifestPlaceholders["appName"] = companyText("name", "BPM")
    }

    signingConfigs {
        if (signing != null) {
            create("company") {
                storeFile = file(signing.getProperty("storeFile"))
                storePassword = signing.getProperty("storePassword")
                keyAlias = signing.getProperty("keyAlias")
                keyPassword = signing.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        release {
            signingConfig = if (signing != null) signingConfigs.getByName("company") else signingConfigs.getByName("debug")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

dependencies {
    coreLibraryDesugaring("com.android.tools:desugar_jdk_libs:2.1.4")
}

flutter {
    source = "../.."
}

// Android's pushes go through the company's Firebase project: only when its google-services.json is in the build.
if (file("google-services.json").exists()) {
    apply(plugin = "com.google.gms.google-services")
}
