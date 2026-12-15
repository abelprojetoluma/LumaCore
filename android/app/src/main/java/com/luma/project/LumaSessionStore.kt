package com.luma.project

import android.content.Context
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey

class LumaSessionStore(context: Context) {
    private val preferences = EncryptedSharedPreferences.create(
        context,
        "luma_secure_session",
        MasterKey.Builder(context)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build(),
        EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
        EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
    )

    fun accessToken(): String? = preferences.getString(KEY_ACCESS_TOKEN, null)

    fun saveAccessToken(token: String) {
        require(token.isNotBlank())
        preferences.edit().putString(KEY_ACCESS_TOKEN, token).apply()
    }

    fun clear() {
        preferences.edit().clear().apply()
    }

    private companion object {
        const val KEY_ACCESS_TOKEN = "access_token"
    }
}
