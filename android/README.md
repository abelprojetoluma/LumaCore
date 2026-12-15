# Luma Android client — alpha foundation

Native Android client built with Kotlin and Jetpack Compose.

## Included

- Login against `POST /api/v1/auth/login`.
- Access token stored with AndroidX encrypted preferences.
- Bearer token attached to API requests.
- Logout calls the LumaCore logout endpoint and clears local session state.
- Conversation screen uses the shared chat request/response contract.

## API configuration

The build uses `https://localhost/` as a safe placeholder. Supply the deployed HTTPS API URL:

```bash
gradle -p android -PLUMA_API_BASE_URL=https://your-api-host/ :app:assembleDebug
```

For Android Emulator local development, configure a development HTTPS endpoint reachable through `10.0.2.2`. The client does not disable TLS certificate validation.

## Chat integration status

The client targets `POST /api/v1/chat/messages`, which must be delivered by LumaCore Workstream 3. Until that endpoint is merged and deployed, login can be exercised against the current auth API, but sending chat messages will return an API error.

No AI-provider key is included in the application. Provider credentials remain server-side.
