package com.luma.project

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val sessionStore = LumaSessionStore(applicationContext)
        val api = LumaApiClient.create(BuildConfig.API_BASE_URL) { sessionStore.accessToken() }

        setContent {
            MaterialTheme {
                Surface(modifier = Modifier.fillMaxSize()) {
                    val scope = rememberCoroutineScope()
                    var token by remember { mutableStateOf<String?>(null) }
                    var username by remember { mutableStateOf("") }
                    var password by remember { mutableStateOf("") }
                    var message by remember { mutableStateOf("") }
                    var conversationId by remember { mutableStateOf<String?>(null) }
                    var busy by remember { mutableStateOf(false) }
                    var error by remember { mutableStateOf<String?>(null) }
                    val messages = remember { mutableStateListOf<Pair<String, String>>() }

                    LaunchedEffect(Unit) { token = sessionStore.accessToken() }

                    if (token.isNullOrBlank()) {
                        Column(
                            modifier = Modifier.fillMaxSize().padding(24.dp),
                            verticalArrangement = Arrangement.spacedBy(12.dp)
                        ) {
                            Text("Projeto Luma", style = MaterialTheme.typography.headlineMedium)
                            Text("Entre para iniciar sua conversa.")
                            OutlinedTextField(
                                value = username,
                                onValueChange = { username = it },
                                label = { Text("Usuário") },
                                modifier = Modifier.fillMaxWidth(),
                                singleLine = true
                            )
                            OutlinedTextField(
                                value = password,
                                onValueChange = { password = it },
                                label = { Text("Senha") },
                                visualTransformation = PasswordVisualTransformation(),
                                modifier = Modifier.fillMaxWidth(),
                                singleLine = true
                            )
                            Button(
                                onClick = {
                                    scope.launch {
                                        busy = true
                                        error = null
                                        try {
                                            val result = api.login(LoginRequest(username, password))
                                            sessionStore.saveAccessToken(result.accessToken)
                                            token = result.accessToken
                                            password = ""
                                        } catch (exception: Exception) {
                                            error = "Não foi possível entrar. Verifique a API e suas credenciais."
                                        } finally {
                                            busy = false
                                        }
                                    }
                                },
                                enabled = !busy && username.isNotBlank() && password.length >= 8
                            ) { Text(if (busy) "Entrando..." else "Entrar") }
                            error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
                        }
                    } else {
                        Column(
                            modifier = Modifier.fillMaxSize().padding(16.dp),
                            verticalArrangement = Arrangement.spacedBy(12.dp)
                        ) {
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                horizontalArrangement = Arrangement.SpaceBetween
                            ) {
                                Text("Conversa com Luma", style = MaterialTheme.typography.titleLarge)
                                Button(onClick = {
                                    scope.launch {
                                        try { api.logout() } catch (_: Exception) { }
                                        sessionStore.clear()
                                        token = null
                                        conversationId = null
                                        messages.clear()
                                    }
                                }) { Text("Sair") }
                            }
                            LazyColumn(
                                modifier = Modifier.weight(1f).fillMaxWidth(),
                                verticalArrangement = Arrangement.spacedBy(8.dp)
                            ) {
                                items(messages) { (speaker, text) ->
                                    Text("$speaker: $text")
                                }
                            }
                            OutlinedTextField(
                                value = message,
                                onValueChange = { message = it },
                                label = { Text("Mensagem") },
                                modifier = Modifier.fillMaxWidth()
                            )
                            Button(
                                onClick = {
                                    val outgoing = message.trim()
                                    if (outgoing.isNotEmpty()) scope.launch {
                                        busy = true
                                        error = null
                                        messages.add("Você" to outgoing)
                                        message = ""
                                        try {
                                            val result = api.sendMessage(
                                                SendChatMessageRequest(conversationId, outgoing)
                                            )
                                            conversationId = result.conversationId
                                            messages.add("Luma" to result.reply)
                                        } catch (exception: Exception) {
                                            messages.removeAt(messages.lastIndex)
                                            message = outgoing
                                            error = "O chat da API ainda não está disponível ou houve uma falha de conexão."
                                        } finally {
                                            busy = false
                                        }
                                    }
                                },
                                enabled = !busy && message.isNotBlank()
                            ) { Text(if (busy) "Enviando..." else "Enviar") }
                            error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
                        }
                    }
                }
            }
        }
    }
}
