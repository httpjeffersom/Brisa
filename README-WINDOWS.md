# Brisa para Windows

**Um feed realmente seu. Focado nos conteúdos que você se inscreveu pra assistir.**

Aplicativo nativo para **Windows 10 e 11**. A janela, a barra de abas, os menus e os ajustes são feitos em **WPF (.NET 8)**; o YouTube roda dentro do **WebView2** (Chromium/Edge). Não é Electron: o app usa a camada nativa do Windows, com os cookies e a conta salvos apenas no seu computador. A barra combina vidro com degradê, navegação em cápsula, abas em pílula com divisórias e busca arredondada — com os botões de legenda do Windows à direita.

> O Brisa não é afiliado ao YouTube nem ao Google. YouTube é marca do Google LLC.
> O app mostra o site do YouTube, com a sua conta, dentro de uma janela própria.

## O que ele faz

Interface nativa do Windows em pt-BR:

- **Seu feed primeiro.** Abre nas Inscrições, em ordem de data, sem a seção
  "Mais relevantes" no meio.
- **Sem Shorts.** Somem das listas, buscas e canais. Link de Short abre como
  vídeo normal.
- **Quatro abas na barra por padrão:** Inscrições, Assistir mais
  tarde, Histórico e Canais. Recomendados, Playlists e Música continuam
  disponíveis e podem ser mostrados nos Ajustes.
- **YouTube Music numa aba**, com a mesma conta, tocando enquanto você navega.
- **Página do vídeo arejada**, player de borda a borda, descrição e comentários
  embaixo e recomendações ao lado (que podem ser desligadas). No modo teatro e
  na tela cheia o player se ajusta à tela, sem cortar o vídeo embaixo.
- **Modo cinema** (Ctrl+Shift+C): no vídeo, o vídeo ocupa a tela inteira do
  monitor — sem a barra nem a faixa superior da janela — com controles que somem
  sozinhos. Nas outras páginas, o mesmo botão de cinema (TV) preenche a tela
  inteira mantendo a barra do Brisa.
- **Barra centralizada:** abas, botão de cinema e busca ficam no meio da janela;
  navegação à esquerda e ações/botões de legenda à direita. Em janelas estreitas
  as abas rolam e a busca encolhe para o grupo continuar centralizado.
- **Janela do Windows:** redimensiona por qualquer borda e canto, e o botão
  maximizar respeita a barra de tarefas.
- **Grade de 1 a 6 colunas**, conforme a largura da janela, com miniaturas e
  textos compactos: numa janela de 1440 px cabem 4 colunas e
  3 linhas à vista.
- **Tema claro/escuro**, **zoom da interface** e **pré-carregamento opcional** das abas.
- **Português, inglês, espanhol e chinês**, seguindo o idioma do Windows ou a
  escolha feita nos ajustes. No modo português, o YouTube também abre em pt-BR.
- **Conta do YouTube no menu da engrenagem:** entrar na conta do Google, trocar de
  conta, ver as notificações, abrir as configurações do YouTube e sair da conta.
  Quando há uma conta conectada, a foto do perfil aparece no lugar da engrenagem;
  ela fica só na memória do app e some ao sair.
- **Os dados de navegação ficam no seu PC.** Ao sair da conta (ou quando a sessão
  expira), o app apaga na hora os cookies, o cache, o armazenamento e o restante do
  perfil WebView2, a foto/URL antigas que versões anteriores guardavam, o registro
  e a pasta inteira `WebView2`, que é recriada vazia. Se a pessoa fechar o app sem
  entrar de novo, esse perfil anônimo também é apagado ao fechar.

## Requisitos

- Windows 10 (versão 1809 ou mais nova) ou Windows 11.
- **WebView2 Runtime** — já vem no Windows 11 e no Windows 10 atualizado. Se faltar,
  o app oferece o download na primeira abertura.
- Para montar a partir do código: **.NET 8 SDK**
  ([download](https://dotnet.microsoft.com/download/dotnet/8.0)).

O pacote gerado por `montar.ps1 -Pacote` é autossuficiente: não precisa do .NET
instalado na máquina de destino, só do WebView2 Runtime.

## Instalar

### Pelo pacote pronto

1. Baixe `Brisa-<versão>-win-x64.zip` (ou `win-arm64`) em `dist/` ou na página de
   versões.
2. Extraia para uma pasta sua, por exemplo `Área de Trabalho\Brisa`.
3. Abra `Brisa.exe`. Se quiser, crie um atalho na Área de Trabalho ou no Menu Iniciar.

### Montando a partir do código

No PowerShell, dentro desta pasta:

```powershell
.\montar.ps1
```

O script compila em Release, instala em `Área de Trabalho\Brisa`, cria o atalho no
Menu Iniciar e abre o app.

Outras opções:

```powershell
.\montar.ps1 -SemAbrir            # monta e instala, sem abrir
.\montar.ps1 -Pacote              # gera dist\Brisa-<versão>-win-x64.zip
.\montar.ps1 -Arquitetura ambos   # gera x64 e arm64 (instala a do processador atual)
.\montar.ps1 -Desinstalar         # remove o app e o atalho; mantém seus dados
```

Também aceita opções com prefixo duplo: `.\montar.ps1 --pacote`, `--sem-abrir`,
`--desinstalar`, `--ambos`, `--x64`, `--arm64`.

Se o PowerShell bloquear o script:

```powershell
powershell -ExecutionPolicy Bypass -File .\montar.ps1
```

Para só compilar durante o desenvolvimento:

```powershell
dotnet build .\windows\Brisa\Brisa.csproj -c Debug
dotnet run --project .\windows\Brisa\Brisa.csproj
```

## Atalhos

| Atalho | O que faz |
|---|---|
| Ctrl+1 a Ctrl+7 | Abre as abas, na ordem da barra |
| Ctrl+F ou Ctrl+L | Busca |
| Ctrl+[ ou Alt+← | Voltar |
| Ctrl+] ou Alt+→ | Avançar |
| Ctrl+R ou F5 | Recarregar |
| Ctrl+Shift+C | Modo cinema no vídeo ou preencher a tela |
| Ctrl++ / Ctrl+- / Ctrl+0 | Aumentar, diminuir e voltar o tamanho da interface |
| F11 ou Ctrl+Shift+F | Tela cheia |
| Ctrl+M | Minimizar |
| Ctrl+Q | Sair do Brisa |

No modo cinema: a janela usa a resolução inteira do monitor (a barra e a faixa
superior somem), espaço pausa, ← e → pulam 10 segundos e Esc sai. O clique duplo
alterna entre tela cheia e a janela normal.
Fora do vídeo, o botão de cinema preenche a tela mantendo a barra; clique nele de
novo ou aperte Esc para voltar ao tamanho anterior.

## Ajustes

No botão de conta/ajustes (engrenagem ou foto do perfil), no canto direito da barra,
fica o menu com duas seções:

**Conta do YouTube:**

- Entrar na conta do Google;
- Trocar de conta;
- Notificações;
- Configurações do YouTube;
- Sair da conta.

**Configurações do aplicativo:**

- abas visíveis na barra;
- tema claro ou escuro;
- idioma (português, inglês, espanhol, chinês ou automático);
- ícone do aplicativo (Brisa ou YouTube);
- recomendações ao lado dos comentários (exibir/ocultar a coluna "A seguir");
- tamanho da interface;
- pré-carregamento das abas (desligado, principais ou todas);
- Sobre, atalhos de teclado e Sair do Brisa.

As preferências ficam em `%LOCALAPPDATA%\Brisa\preferencias.json`. A conta, os
cookies, o armazenamento das páginas e o cache ficam em `%LOCALAPPDATA%\Brisa\WebView2`.
Ao sair da conta, todos os vestígios dela são removidos na hora: cookies, cache,
histórico e armazenamento são limpos pelo próprio WebView2, o registro (`brisa.log`)
e backups antigos são descartados, a foto do perfil sai da barra e a pasta
`WebView2` inteira é apagada e recriada vazia. O marcador `limpar-webview.txt`
garante que, se algum arquivo ainda estiver preso ou o app for fechado no meio da
saída, a pasta é apagada ao fechar ou na próxima abertura. Ao fechar o app depois
de uma saída de conta, o perfil anônimo recriado também é apagado. O marcador só
some quando a pessoa entra de novo. Para recomeçar do zero, feche o app e apague
a pasta `WebView2`.

## Como é feito

O aplicativo mantém uma página WebView2 por aba, com suspensão automática das abas inativas (exceto Música), CSS/JS injetado no YouTube e os fluxos de tema, zoom, idioma e cinema.

| Componente | Caminho |
|---|---|
| Janela, abas, menus, cinema e conta | `windows/Brisa/MainWindow*.cs` |
| Textos e traduções | `windows/Brisa/Servicos/Textos.cs` |
| Estilo injetado no YouTube | `windows/Brisa/Recursos/estilo.css` |
| Regras de página injetadas | `windows/Brisa/Recursos/tela.js` |
| Testes unitários | `windows/Brisa.Tests/` |
| Compilação e pacotes | `montar.ps1` |
| Motor web | WebView2 (Chromium/Edge) |
| Interface nativa | WPF + Mica e botões de legenda do Windows |

O CSS e o JS injetados são compostos em tempo de execução com o tema, o idioma, a
cor de destaque do Windows e a opção de recomendações, e reinstalados quando essas
preferências mudam.

O YouTube muda o site de tempos em tempos. Quando algo quebrar, quase sempre o
conserto é no `estilo.css` ou no `tela.js`.

## Modo de depuração

O modo de depuração só fica disponível em builds `Debug`, quando a variável
`BRISA_DEPURAR` (ou `YT_DEPURAR`) aponta para uma pasta:

```powershell
$env:BRISA_DEPURAR = "$env:TEMP\brisa-depurar"
.\windows\Brisa\bin\Debug\net8.0-windows\Brisa.exe
```

A cada segundo o app olha os arquivos dessa pasta:

| Arquivo | Efeito |
|---|---|
| `ir.txt` | abre o endereço escrito nele na aba à vista |
| `aba.txt` | troca para a aba do caminho escrito nele |
| `estado` | grava `estado.txt` com as páginas abertas |
| `comando.js` | roda o JavaScript na página e grava `resultado.txt` |
| `foto` | vira `foto.png` (captura da página) |
| `tema.txt` | `claro` ou `escuro` |
| `idioma.txt` | `pt-BR`, `en`, `es`, `zh-CN` ou `auto` |
| `zoom.txt` | `+`, `-`, `0` ou um número (0,5 a 2,0) |
| `cinema.txt` | entra ou sai do modo cinema |
| `tela-cheia.txt` | entra ou sai da tela cheia |
| `pre.txt` | `desligado`, `principais` ou `todas` |
| `recomendacoes.txt` | liga, desliga ou alterna as recomendações |
| `aseguir.txt` | liga, desliga ou alterna a coluna "A seguir" |
| `ocultar.txt` | mostra/esconde a aba do caminho escrito nele |
| `verificar-conta` | força a verificação da sessão da conta |
| `menu` | abre o menu de conta e ajustes |
| `menu-itens` | grava `menu-itens.txt` com os itens do menu |
| `conta-acao.txt` | `entrar`, `trocar`, `notificacoes` ou `configuracoes` |
| `sair-conta` | sai da conta e apaga todos os dados dela |

## Licença

[MIT](LICENSE). Use, copie e modifique à vontade.
