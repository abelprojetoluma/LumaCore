# Frente 1 — Contratos compartilhados LumaCore ↔ Luma.AI

## Objetivo
Estabilizar os contratos versionados que permitem às cinco frentes evoluir em paralelo sem criar integrações incompatíveis.

## Responsabilidades
- LumaCore é a autoridade de identidade, sessão e autorização.
- O host confiável cria e vincula o escopo autorizado da conversa.
- Luma.AI recebe somente contexto autorizado; não aceita do cliente identificadores que escolham família, membro ou conversa.
- Cliente Android conversa somente com a API do servidor.
- Chaves de provedores de IA existem somente no servidor.

## Contratos a definir
1. Identidade autenticada e sessão confiável.
2. Escopo autorizado de conversa e memória.
3. Requisição/resposta de chat e metadados mínimos.
4. Erros, cancelamento, timeout e expiração de sessão.
5. Versionamento e compatibilidade entre pacote NuGet e API.

## Critérios de aceite
- Contratos documentados e versionados.
- Testes de contrato cobrindo sucesso, incompatibilidade e acesso negado.
- Nenhum identificador de autorização é confiado quando fornecido pelo cliente.
- Fluxo ponta a ponta documentado.

## Integração
Esta frente começa imediatamente. As demais podem usar interfaces provisórias documentadas, mas qualquer mudança deve atualizar os contratos e seus testes.