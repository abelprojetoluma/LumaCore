package com.luma.project

import okhttp3.Interceptor
import okhttp3.OkHttpClient
import okhttp3.Request
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.POST

data class LoginRequest(
    val username: String,
    val password: String,
    val rememberMe: Boolean = true
)

data class LoginResponse(val accessToken: String)

data class SendChatMessageRequest(
    val conversationId: String?,
    val content: String
)

data class SendChatMessageResponse(
    val conversationId: String,
    val reply: String,
    val createdAt: String
)

interface LumaApi {
    @POST("api/v1/auth/login")
    suspend fun login(@Body request: LoginRequest): LoginResponse

    // This route is the shared chat contract target; it becomes usable when the
    // authenticated chat endpoint in LumaCore Workstream 3 is merged and deployed.
    @POST("api/v1/chat/messages")
    suspend fun sendMessage(@Body request: SendChatMessageRequest): SendChatMessageResponse

    @POST("api/v1/auth/logout")
    suspend fun logout(): retrofit2.Response<Unit>
}

object LumaApiClient {
    fun create(baseUrl: String, accessToken: () -> String?): LumaApi {
        require(baseUrl.startsWith("https://") || baseUrl.startsWith("http://10.0.2.2")) {
            "Use HTTPS, except for the Android emulator's local development bridge."
        }
        val authInterceptor = Interceptor { chain ->
            val original: Request = chain.request()
            val token = accessToken()
            val request = original.newBuilder().apply {
                if (!token.isNullOrBlank()) {
                    header("Authorization", "Bearer $token")
                }
            }.build()
            chain.proceed(request)
        }
        val client = OkHttpClient.Builder()
            .addInterceptor(authInterceptor)
            .build()
        return Retrofit.Builder()
            .baseUrl(if (baseUrl.endsWith("/")) baseUrl else "$baseUrl/")
            .client(client)
            .addConverterFactory(GsonConverterFactory.create())
            .build()
            .create(LumaApi::class.java)
    }
}
