# Frente 5 — Cliente Android inicial

## Objetivo
Entregar o primeiro cliente Android funcional conectado à API autenticada do Projeto Luma.

## Contratos e dependências
- Consumir os DTOs compartilhados de chat e os endpoints versionados do LumaCore.
- O fluxo de login existente é `POST /api/v1/auth/login`; logout autenticado é `POST /api/v1/auth/logout`.
- O endpoint de chat ainda precisa ser implementado e validado na Frente 3. Até lá, o cliente deve usar mock local para desenvolvimento visual, sem simular sucesso de servidor.
- O aplicativo nunca se conecta diretamente ao provedor de IA e nunca contém credenciais do provedor.

## Entregas do cliente
1. Estrutura de projeto Android e build reproduzível em GitHub Actions.
2. Login e logout com tratamento de sessão expirada.
3. Armazenamento seguro da sessão usando armazenamento protegido pelo Android.
4. Tela de conversa com envio, recebimento e estados de carregamento/erro.
5. Endereço da API configurável por ambiente e HTTPS obrigatório fora do desenvolvimento local.
6. Testes para serialização dos contratos, sessão e tratamento de falhas de rede.
7. Instruções para gerar APK de debug e validar em dispositivo.

## Critérios de aceite
- App autentica no servidor e envia mensagem pelo fluxo Luma.AI.
- Resposta aparece na conversa e memória permanece no servidor.
- Falhas de rede e expiração de sessão são tratadas explicitamente.
- Build Android reproduzível e teste documentado em dispositivo.

## Regra de integração
Desenvolver contra contratos versionados e mocks de API enquanto o host evolui. Não duplicar regras de identidade, autorização ou memória no aplicativo.