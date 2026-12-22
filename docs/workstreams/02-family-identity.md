# Frente 2 — Identidade familiar persistente

## Objetivo

Estabelecer a identidade familiar no servidor como fonte única de autorização para o Projeto Luma. A família é um limite de isolamento de dados; uma conta autenticada só acessa os participantes e conversas das famílias às quais possui vínculo ativo.

## Decisões de domínio

1. **Family** representa o núcleo familiar e possui chave interna numérica, identificador público aleatório (GUID), nome, data de criação e estado ativo/inativo.
2. **FamilyMembership** liga uma conta `UserEntity` a uma família. Deve registrar papel (Owner/Adult/Member), estado (Active/Invited/Suspended/Removed), datas de criação/ativação e, quando aplicável, quem convidou.
3. A identidade de conversa continua sendo `ParticipantEntity`. Como `UserEntity` já possui `ParticipantId` obrigatório e único, o servidor resolve o participante a partir do usuário autenticado; o cliente nunca informa um ParticipantId como prova de identidade.
4. A primeira versão permite que um usuário pertença a mais de uma família, mas mantém no máximo um vínculo ativo por par (FamilyId, UserId). A família ativa será selecionada por contexto de servidor validado, não por um FamilyId confiado cegamente no corpo da requisição.
5. A remoção/suspensão de um vínculo deve bloquear novas requisições imediatamente, sem apagar o usuário, o participante ou o histórico de conversas.

## Identidade de requisição e sessão

- O JWT deve identificar o usuário por um identificador imutável (`UserId`) no claim `sub`; username é atributo de exibição/login, não chave de autorização.
- O JWT deve conter um `jti` único. Para o adaptador Luma.AI, o `jti` validado pode ser usado como `SessionId` da requisição, desde que o host verifique expiração e ausência em `RevokedJwts` em cada operação protegida.
- O host resolve `UserId -> UserEntity -> ParticipantId -> FamilyMembership` consultando o banco. Nenhum `FamilyId`, `MemberId` ou `ParticipantId` enviado pelo cliente é aceito como autoridade.
- A identidade confiável entregue ao adaptador (`LumaHostIdentity`) só pode ser construída depois dessas verificações, incluindo sessão não revogada e membership ativo.

## Autorização de conversas

Antes de chamar o modelo ou ler/escrever memória:

1. Resolver usuário e membership ativo no servidor.
2. Resolver a conversa por seu identificador público.
3. Exigir uma linha em `ConversationParticipants` para o `ParticipantId` derivado do usuário autenticado.
4. Se a conversa pertencer a um escopo familiar, exigir também que ela esteja associada à família ativa autorizada.
5. Negar a operação antes de instanciar o motor Luma.AI quando qualquer verificação falhar.

O identificador de conversa enviado pelo cliente é apenas um localizador. Ele nunca concede acesso.

## Persistência e integridade

- Índices únicos: `Family.PublicId`; `FamilyMembership(FamilyId, UserId)`.
- Índices de consulta: `FamilyMembership(UserId, Status)` e `FamilyMembership(FamilyId, Status)`.
- FKs com integridade referencial para família e usuário.
- Datas armazenadas em UTC.
- Exclusão lógica/suspensão para preservar auditoria e histórico; não usar cascata que apague conversas ou mensagens.
- A migration e o model snapshot EF Core devem ser gerados/atualizados juntos e testados nos provedores suportados (SQLite, PostgreSQL e SQL Server).

## Sequência de implementação

1. Adicionar entidades, enums e IDs tipados no projeto `LumaCore.Data`.
2. Registrar DbSets, conversores, configurações, migration e snapshot.
3. Criar serviço de resolução de identidade familiar com consultas somente ao banco.
4. Substituir autenticação bootstrap em memória por autenticação persistente com hash de senha já existente no domínio, após validar os contratos de criação/seed de usuários.
5. Emitir claims imutáveis de usuário e `jti`; manter validação de revogação.
6. Cobrir membership ativo/inativo, usuário sem família, sessão revogada e tentativas de acesso cruzado com testes.

## Critérios de aceite

- Identidade e vínculos sobrevivem a reinicializações e são consultados no banco.
- Suspensão/remoção de membership bloqueia o acesso sem apagar histórico.
- Não existe confiança em identificadores de família/membro/participante enviados pelo cliente.
- Sessão expirada ou revogada é recusada antes de qualquer acesso à memória/modelo.
- Testes de integração comprovam isolamento entre famílias e conversas.
- Migration e snapshot estão sincronizados; CI executa build e testes.

## Limite de segurança

Até a conclusão dos critérios acima, a API de chat permanece fechada. O adaptador LumaCore ↔ Luma.AI é uma ponte interna, não substitui autenticação, sessão ou autorização do host.
