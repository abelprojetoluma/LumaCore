# Frente 5 — Cliente Android inicial

## Objetivo
Entregar o primeiro cliente Android funcional conectado à API do Projeto Luma.

## Escopo
- Criar/organizar o módulo Android sem acoplar o app ao armazenamento interno.
- Login/logout e armazenamento seguro da sessão usando mecanismos nativos.
- Tela de conversa com envio e recebimento de mensagens.
- Estados de carregamento, erro, reconexão e sessão expirada.
- Endpoint configurável por ambiente e HTTPS.
- Nenhuma chave de provedor de IA no aplicativo.
- Testes disponíveis e instruções reproduzíveis de build/instalação.

## Critérios de aceite
- App autentica no servidor e envia mensagem pelo fluxo Luma.AI.
- Resposta aparece na conversa e memória permanece no servidor.
- Falhas de rede e expiração de sessão são tratadas explicitamente.
- Build Android reproduzível e teste documentado em dispositivo.

## Coordenação
Desenvolver contra contratos versionados e mocks de API enquanto o host evolui. Se for necessário um repositório Android separado, propor essa separação sem duplicar regras de negócio.