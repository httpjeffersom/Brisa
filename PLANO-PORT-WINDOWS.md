# Plano de port do Brisa para Windows

## Diagnóstico do original

- App nativo de macOS em Swift (AppKit + WKWebView), sem Electron, mantido no repositório original [pinhoco/Brisa](https://github.com/pinhoco/Brisa).
- [`fonte/main.swift`](https://github.com/pinhoco/Brisa/blob/main/fonte/main.swift): janela, barra de ferramentas nativa, uma `WKWebView` por aba,
  pré-carregamento, tema, zoom, modo cinema, menus, conta e modo de depuração.
- [`fonte/Textos.swift`](https://github.com/pinhoco/Brisa/blob/main/fonte/Textos.swift): textos de interface em português, inglês e espanhol, além do
  idioma enviado à página do YouTube (cookie `PREF`).
- [`web/estilo.css`](https://github.com/pinhoco/Brisa/blob/main/web/estilo.css): reestilização do YouTube (sem Shorts, grade adaptável, player
  arejado, cartões, vidro, modo cinema, playlists).
- [`web/tela.js`](https://github.com/pinhoco/Brisa/blob/main/web/tela.js): regras dentro da página (tema, Shorts, teatro, capas em alta,
  avatares de canal, modo cinema, navegação interna, textos e tela cheia).
- O login e os cookies ficam no armazenamento local do WebKit; nada é enviado a
  servidores do Brisa.

## Arquitetura do port

- **Aplicativo nativo Windows em .NET 8 + WPF** (`windows/Brisa`), com **WebView2**
  (Chromium/Edge) no lugar do WKWebView. WPF é a camada nativa do sistema; o
  WebView2 mantém o mesmo modelo de uma página por aba e o mesmo armazenamento de
  cookies/login.
- **Chrome customizado no estilo do macOS** (barra de vidro com degradê, navegação
  em cápsula, abas segmentadas em pílula, busca arredondada, botões circulares e
  botões de legenda do Windows), sobre Mica no Windows 11, com Segoe UI Variable e
  Segoe Fluent Icons.
- **Persistência** em `%LOCALAPPDATA%\Brisa\preferencias.json` (tema, idioma,
  abas ocultas, zoom, recomendações, pré-carregamento, posição da janela e estado
  da sessão para limpar os dados locais quando ela termina). Ao detectar a saída
  da conta (endereço de logout, sessão expirada ou cookies antigos sem sessão),
  o app apaga cookies, cache, armazenamento, registro e a foto/URL de versões
  anteriores, e remove a pasta do WebView2 na abertura seguinte.
- **Ponte página ↔ app** por `window.chrome.webview.postMessage` e
  `WebMessageReceived`; a injeção de CSS/JS continua sendo feita em
  `DocumentCreated`, como no original.
- **pt-BR como padrão**: todos os textos, menus, atalhos, diálogos e tooltips em
  português do Brasil. O seletor de idioma (pt-BR, inglês, espanhol, chinês e automático)
  é preservado para não remover funcionalidade; o YouTube é fixado em `hl=pt-BR`
  no modo português.

## Etapas de execução

1. Clonar e mapear o repositório original (feito).
2. Validar toolchain Windows: .NET 8, WPF, WebView2 Runtime e NuGet (feito).
3. Criar a solução WPF e a infraestrutura (preferências, idioma, tema, interop
   DWM/WebView2) (feito).
4. Portar a barra nativa: navegação, abas, busca, cinema, tema, menu de
   ajustes, atalhos de teclado e chrome no estilo do macOS (feito).
5. Portar o modelo de páginas: uma WebView2 por aba, pré-carregamento, descarte
   de páginas caídas, atualização em segundo plano, zoom e grade adaptável (feito).
6. Portar as regras web: `estilo.css` reestilizado para o padrão visual do
   Windows e `tela.js` adaptado à ponte do WebView2 (feito).
7. Implementar modo cinema, tela cheia, idioma do YouTube,
   links externos, janelas novas e Shorts (feito).
8. Manter o modo de depuração (`BRISA_DEPURAR`/`YT_DEPURAR`) com `comando.js`,
   `resultado.txt`, `foto.png`, `ir.txt`, `aba.txt` e `estado.txt` (feito).
9. Compilar, executar, validar com capturas de tela e testes de fumaça (feito).
10. Documentar em pt-BR, criar `montar.ps1` e preservar a licença MIT (feito).

## Validações feitas

- Compilação Debug e Release sem avisos nem erros.
- Login do Google no WebView2 com agente de usuário do Chrome (sem `Edg/`).
- Inscrições, página de vídeo, YouTube Music, busca e grade de 1 a 6 colunas.
- Quatro abas por padrão na barra, com as sete disponíveis nos Ajustes,
  atalhos Ctrl+1..7, ocultar/mostrar e persistência das escolhas.
- Tema claro/escuro (Mica no Windows 11), tela cheia e modo cinema preenchendo a
  tela inteira. O botão de cinema (TV) funciona em todas as abas: no vídeo entra no
  modo cinema, com a página usando a resolução inteira do monitor (sem barra nem
  faixa superior), e nas outras páginas preenche a tela mantendo a barra e
  restaurando a janela anterior ao sair.
- Janela redimensionável por todas as bordas e cantos; maximizar na área de
  trabalho do monitor, respeitando a barra de tarefas.
- Barra no estilo do macOS validada nos dois temas, com a aba Música mantendo o
  chrome escuro mesmo no tema claro. Abas, cinema e busca centralizados na
  janela (navegação à esquerda, ações e botões de legenda à direita), com as abas
  rolando e a busca encolhendo em janelas estreitas.
- Player do vídeo cabendo na tela em todas as situações: janela normal, teatro,
  tela cheia do app e modo cinema, sem cortar o vídeo no rodapé. Medições no DOM
  confirmaram `1569×848` (normal), `2560×980` (maximizado) e `2560×1080` (tela
  cheia e cinema) para a área do player e para o vídeo.
- Idiomas pt-BR/en/es/zh-CN, cookie `PREF` do YouTube e tradução da interface.
- Troca do ícone do aplicativo (Brisa ou YouTube) nos Ajustes, aplicada na hora.
- Coluna "A seguir" com opção própria nos Ajustes, independente das recomendações.
- Zoom de 0,5 a 2,0, recomendações ligadas/desligadas e pré-carregamento
  (`desligado`, `principais`, `todas`).
- Redirecionamento de Shorts para `/watch?v=...`, links externos e `mailto:`.
- Remoção de todos os vestígios da conta ao sair ou quando a sessão expira:
  cookies/dados do WebView2 apagados na hora, registro descartado, preferências
  antigas sem foto/URL e pasta `WebView2` apagada na próxima abertura.
- `montar.ps1`: build, instalação, atalho e pacotes `win-x64`/`win-arm64`.
