# ARKON — regras do repositório

Projeto Unity em `ArkonUnity/` (Unity 6.6 / 6000.6.11f1, URP). Repositório: https://github.com/ffaahsiilva-eng/ARKON_BETA

## Commits

- Toda alteração no jogo termina em commit e `git push` para `origin/main`. Sem exceção, sem esperar pedido.
- Separe em commits por assunto quando houver assuntos distintos (ex.: conteúdo/cena vs. pacotes/infra).
- Mensagens em português, imperativo, curtas, dizendo o que muda no jogo.
- Nunca commitar `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln` — já cobertos pelo `.gitignore` da raiz.
- Arquivos `.meta` acompanham sempre o asset correspondente.

## Editor

- Bridge MCP for Unity: `http://127.0.0.1:8080/mcp`, sobe automático ao abrir o projeto.
- Cena principal: `Assets/Scenes/ArkonMain.unity`.
