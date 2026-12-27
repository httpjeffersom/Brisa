# Brisa para Windows

**Um feed realmente seu. Focado nos conteúdos que você se inscreveu pra assistir.**

Aplicativo nativo para **Windows 10 e 11**, construído em **.NET 8, WPF e WebView2** — sem Electron. O YouTube roda em uma janela própria com interface Fluent/Mica, com conta, cookies e dados de navegação armazenados apenas no seu computador.

![Brisa para Windows — Inscrições](docs/inscricoes.png)

> O Brisa não é afiliado ao YouTube nem ao Google.

## Como rodar

```powershell
.\montar.ps1
```

O script compila em Release, instala em `Área de Trabalho\Brisa`, cria o atalho no Menu Iniciar e abre o app. Para só compilar:

```powershell
dotnet build .\windows\Brisa\Brisa.csproj -c Release
```

Requisitos: Windows 10 1809+ ou Windows 11, WebView2 Runtime e .NET 8 SDK para compilar. O pacote gerado por `.\montar.ps1 -Pacote` é autossuficiente para o sistema-alvo.

Documentação completa: [README-WINDOWS.md](README-WINDOWS.md).

## Desenvolvimento

```powershell
dotnet restore .\Brisa.sln
dotnet build .\Brisa.sln -c Release
dotnet test .\windows\Brisa.Tests\Brisa.Tests.csproj -c Release
dotnet run --project .\windows\Brisa\Brisa.csproj
```

Para gerar pacotes distribuíveis (`dist\Brisa-<versão>-win-x64.zip` e `win-arm64.zip`, com os arquivos dentro de uma pasta):

```powershell
.\montar.ps1 -Pacote -Arquitetura ambos
```

## Principais recursos

- Quatro abas na barra por padrão — Inscrições, Assistir mais tarde, Histórico e Canais. Recomendados, Playlists e Música continuam disponíveis nos Ajustes, com atalhos `Ctrl+1..7` seguindo as abas visíveis.
- Suspensão automática de abas inativas (`MemoryUsageTargetLevel = Low` + `TrySuspendAsync`) e atualização sob demanda ao voltar para a aba (exceto **Música**, que continua tocando em segundo plano).
- Página inicial nas Inscrições; Shorts escondidos e links de Short abertos como vídeo normal; grade adaptável de 1 a 6 colunas.
- Página de vídeo arejada, modo cinema, janela cheia, tela cheia e opção de mostrar/ocultar a coluna "A seguir".
- Tema claro/escuro com Mica no Windows 11, zoom de 0,5 a 2,0, idiomas pt-BR/en/es/zh-CN/automático e cookie `PREF` do YouTube no idioma escolhido.
- Privacidade local: dados de navegação apenas no WebView2, foto de perfil só em memória (restrita a `https` em domínios do Google), limpeza completa ao sair da conta e ocultação de "Entrar na conta do Google" após login.
- Endurecimento de segurança: modo de depuração (`BRISA_DEPURAR`/`YT_DEPURAR`) ativo apenas em `Debug`, validação de origem nas mensagens da página e sanitização de URLs no log.
- Links externos abertos no navegador padrão (somente `http`, `https` e `mailto:`).
- Persistência em `%LOCALAPPDATA%\Brisa\preferencias.json`; dados de navegação em `%LOCALAPPDATA%\Brisa\WebView2`.

## Estrutura

- `windows/Brisa/` — aplicativo Windows em WPF e WebView2 (com CSS/JS em `windows/Brisa/Recursos/`).
- `windows/Brisa.Tests/` — testes unitários das regras puras (abas, navegação, preferências, memória, conta e segurança).
- `docs/` — capturas de tela do aplicativo Windows.
- `montar.ps1` — compilação, instalação e geração de pacotes.
- `README-WINDOWS.md` — documentação detalhada do app Windows.
- `PLANO-PORT-WINDOWS.md` — arquitetura e etapas da implementação Windows.

## Integração contínua

O GitHub Actions compila a solução em `Release` e executa os testes unitários no Windows para pull requests e pushes na branch principal. Releases publicados a partir de uma tag `v*` geram pacotes x64 e ARM64 automaticamente.

## Créditos e Licença

Projeto derivado de [pinhoco/Brisa](https://github.com/pinhoco/Brisa) e adaptado como aplicativo nativo para Windows.
Licença MIT. O Brisa não é afiliado ao YouTube nem ao Google.
