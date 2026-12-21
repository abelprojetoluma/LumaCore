# Frente 5 — Cliente Android inicial

## Objetivo
Entregar o primeiro cliente Android conectado à API autenticada do Projeto Luma.

## Implementado nesta etapa
- Projeto Android nativo Kotlin + Jetpack Compose em `android/`.
- Tela inicial de login integrada a `POST /api/v1/auth/login`.
- Armazenamento local do access token usando AndroidX EncryptedSharedPreferences.
- Interceptor HTTP que envia o token como Bearer.
- Ação de logout que chama `POST /api/v1/auth/logout` e limpa a sessão local.
- Tela de conversa com estados de carregamento e erro.
- DTOs Android compatíveis com o contrato compartilhado de chat.
- URL da API configurável por `-PLUMA_API_BASE_URL=...`; HTTPS é exigido, com exceção restrita ao bridge local do emulador.
- Workflow GitHub Actions para montar o APK de debug.

## Arquivos principais
- `android/settings.gradle.kts`
- `android/app/build.gradle.kts`
- `android/app/src/main/java/com/luma/project/MainActivity.kt`
- `android/app/src/main/java/com/luma/project/LumaApi.kt`
- `android/app/src/main/java/com/luma/project/LumaSessionStore.kt`
- `.github/workflows/android-client.yml`

## Dependência pendente
O cliente chama `POST /api/v1/chat/messages`, endpoint que ainda precisa ser implementado e integrado pela Frente 3. O login já pode ser validado contra o host atual, mas o chat ponta a ponta depende do endpoint e da integração Luma.AI.

## Critérios de aceite restantes
- Build Android reproduzível e workflow verde.
- Testes para serialização, sessão e falhas de rede.
- Endpoint de chat disponível no LumaCore.
- APK de debug instalado e validado em dispositivo real.

## Segurança e integração
- O aplicativo não contém credenciais do provedor de IA.
- O token fica em armazenamento criptografado do Android.
- Não desabilitar validação TLS.
- Não duplicar regras de identidade, autorização ou memória no cliente.
