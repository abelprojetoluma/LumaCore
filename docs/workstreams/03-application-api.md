# Frente 3 — Host/API do Projeto Luma

## Objetivo
Conectar o cliente à autoridade LumaCore e ao motor Luma.AI por uma API autenticada.

## Base já existente
- O host ASP.NET Core .NET 10 já registra autenticação JWT e autorização.
- O grupo versionado já mapeia os recursos de autenticação, usuário, sistema e saúde.
- Login, logout, whoami e introspecção já estão no recurso de autenticação.
- Os DTOs compartilhados de chat estão em `LumaCore.Api.Contracts.Chat`.
- O contrato define `ConversationId` somente como localizador; ele nunca concede acesso.

## Arquivos de referência existentes
- `src/LumaCore.Api/Program.Services.cs`
- `src/LumaCore.Api/Program.Pipeline.cs`
- `src/LumaCore.Api/Features/Auth/EndpointMapping.cs`
- `src/LumaCore.Api.Contracts/Chat/SendChatMessageRequest.cs`
- `src/LumaCore.Api.Contracts/Chat/SendChatMessageResponse.cs`

## Implementação pendente
1. Adicionar o serviço de aplicação de chat e o endpoint versionado autenticado.
2. Derivar principal, família e sessão exclusivamente do contexto autenticado do servidor.
3. Resolver e autorizar a conversa no armazenamento antes de criar o escopo Luma.AI.
4. Criar instância de motor/memória limitada ao escopo da requisição; nunca usar singleton compartilhado.
5. Persistir o turno e só então devolver a resposta.
6. Padronizar erros, cancelamento, timeout e logs sem conteúdo de mensagens ou segredos.
7. Integrar o adaptador confiável e o pacote Luma.AI após a versão correta estar disponível no feed.

## Critérios de aceite
- Fluxo login → sessão → chat executável em teste.
- Sessão inválida ou acesso negado impede chamada ao modelo e gravação de memória.
- Acesso cruzado entre famílias/conversas é negado.
- Testes HTTP e de integração incluídos no CI.
- Segredos do provedor permanecem somente no servidor.

## Regra
Não confiar em identificadores de família, membro ou autorização enviados pelo cliente. Não duplicar regras de identidade/memória no cliente.