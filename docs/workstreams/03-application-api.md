# Frente 3 — Host/API do Projeto Luma

## Objetivo
Criar a camada de aplicação que conecta o cliente, a autoridade LumaCore e o motor Luma.AI.

## Escopo
- Host/API mínimo para autenticação, sessão, identidade e chat.
- Validar autorização no servidor em cada operação sensível.
- Criar o escopo confiável da conversa antes de chamar Luma.AI.
- Consumir o pacote Luma.AI pelo caminho autorizado.
- Padronizar erros, cancelamento, limites e logs sem conteúdo sensível.
- Configuração por ambiente e instruções de execução local.

## Critérios de aceite
- Fluxo login → sessão → chat executável em teste.
- Sessão inválida ou acesso negado impede chamada ao modelo e gravação de memória.
- Segredos do provedor permanecem somente no servidor.
- Testes HTTP e integração incluídos no CI.

## Regra
Não duplicar regras de identidade/memória no cliente. Se o host precisar de projeto/estrutura nova, adicioná-la incrementalmente sem reescrever módulos aprovados.