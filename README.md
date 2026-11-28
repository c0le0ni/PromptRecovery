<div align="center">

<img src="assets/logo.png" width="88" alt="">

# PromptRecovery

**O Win+V dos prompts.** Guarda tudo o que você escreve nos apps de IA, separado prompt por prompt,
pra você nunca mais perder aquele texto longo que sumiu da caixa de digitar.

Windows 10 e 11 · roda só no seu PC · nada vai pra internet

</div>

<br>

![PromptRecovery: lista de prompts à esquerda e o prompt aberto à direita, com as versões](docs/main.png)

## Por que existe

Você escreve um prompt enorme no Claude, troca de sessão, manda outra coisa, e quando volta ele não está mais lá.
Não foi enviado, não está no Ctrl+V, não está em lugar nenhum.

O PromptRecovery fica perto do relógio guardando o que você digita nos apps de IA.
Quando acontecer de novo, você aperta **Ctrl+Alt+V**, acha o prompt e aperta **Enter**: ele volta colado no app em que você estava.

## O que ele faz

- **Separa os prompts sozinho.** Um prompt é tudo o que você escreveu num campo até ele esvaziar (porque você enviou, recortou ou apagou)
  ou até você trocar o texto inteiro. Não é um log de teclas: é a lista dos textos que você realmente escreveu.
- **Guarda as versões.** Escreveu, apagou metade, reescreveu? Cada etapa fica salva, e você navega com **Alt+← / Alt+→**.
  Se você segurou o backspace até apagar tudo, ele sugere o texto de antes de você começar a apagar.
- **Não duplica.** Trocou de sessão e voltou pro rascunho antigo? Ele continua o mesmo item.
- **Guarda o Ctrl+C.** Texto, imagens e arquivos, numa aba separada, por muito mais tempo que o Win+V.
- **Cola de volta.** Enter cola no app em que você estava. Shift+Enter só copia. Dá pra editar ou selecionar um trecho antes.
- **Busca em tudo**, sem ligar pra acento, com o trecho encontrado em destaque.
- **Mostra de onde veio.** Cada item tem o ícone do app, tirado do próprio `.exe` instalado. Quando o prompt foi escrito numa aba
  do navegador ou no terminal, aparece o logo do serviço (Claude, ChatGPT, Gemini, Lovable, Claude Code…) e "via Chrome", "via Terminal".

## Onde ele lê

| | |
|---|---|
| **Apps** | Claude, ChatGPT, Codex, Cursor, Windsurf, VS Code, Antigravity, Kiro, Trae, Zed, Perplexity, Copilot, LM Studio… |
| **Navegadores** | Só as abas com Claude, ChatGPT, Gemini, Lovable, Bolt, v0, Replit, AI Studio, Perplexity e outras no título |
| **Terminais** | Só a caixa de digitar do Claude Code e de CLIs parecidas (o texto entre as duas linhas `────`) |
| **Área de transferência** | Texto, imagens e arquivos (o caminho deles) |

A lista é sua: dá pra tirar ou pôr apps nos ajustes.

## Privacidade

Um app que lê o que você digita precisa merecer confiança. Por isso:

- **Tudo fica no seu PC.** Não tem servidor, conta, telemetria nem atualização automática. A interface é carregada de dentro do `.exe`, sem CDN.
- **Criptografado.** O histórico fica em `%LOCALAPPDATA%\PromptRecovery\store.dat`, comprimido e criptografado com a sua conta do Windows (DPAPI).
  Outro usuário do PC, ou alguém que copie o arquivo, não consegue ler.
- **Não é keylogger.** Ele não grava teclas. Ele lê o texto do campo em foco pela API de acessibilidade do Windows (UI Automation), e só nos apps da lista.
- **Ignora senhas.** Campos de senha e campos com nome de senha, token, chave, cartão, código 2FA etc. são pulados.
  Cópias de gerenciadores de senha (que se marcam como "fora do histórico") também.
- **Apaga ao desligar.** Por padrão, igual ao Win+V: quando o PC desliga ou reinicia, apaga tudo menos o que você fixou.
- **Pausa com um clique.** O botão "Guardando", no topo, para a captura na hora.

## Atalhos

| Tecla | O que faz |
|---|---|
| **Ctrl+Alt+V** | Abre de qualquer lugar (ou Win+Shift+V, se estiver livre no seu PC) |
| **Digitar** | Busca |
| **↑ ↓** | Escolhe o item |
| **Enter** | Cola no app em que você estava |
| **Shift+Enter** | Só copia |
| **Alt+← / Alt+→** | Versão anterior / próxima |
| **Ctrl+P** | Fixa (não some ao desligar) |
| **Del** | Apaga o item |
| **Ctrl+1 / Ctrl+2** ou **Ctrl+Tab** | Prompts / Copiados |
| **Esc** | Limpa a busca, depois fecha |

<table>
  <tr>
    <td><img src="docs/search.png" alt="Busca com o trecho encontrado em destaque"></td>
    <td><img src="docs/clips.png" alt="Aba Copiados com texto, link, imagem e arquivos"></td>
  </tr>
  <tr>
    <td><img src="docs/light.png" alt="Tema claro"></td>
    <td><img src="docs/settings.png" alt="Ajustes"></td>
  </tr>
</table>

## Instalar

Precisa do [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) e do WebView2, que já vem no Windows 11
(no Windows 10, instale o [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)).

1. Baixe o `PromptRecovery.exe` em [Releases](../../releases), ou compile (veja abaixo).
2. Coloque numa pasta fixa, por exemplo `C:\Ferramentas\PromptRecovery\`, e abra.
3. Nos ajustes (a engrenagem), ligue **Iniciar com o Windows**.

Ele fica no ícone perto do relógio. Clique nele ou aperte Ctrl+Alt+V pra abrir.

## Ajustes avançados

Nos ajustes, **Apps, navegadores e terminais** abre o `settings.json`. Salvou, já vale.

| Campo | O que faz | Padrão |
|---|---|---|
| `Apps` | Nomes de processo (sem `.exe`) que ele lê | lista de apps de IA |
| `Browsers` | Navegadores | Chrome, Edge, Firefox, Brave, Arc… |
| `BrowserTitleKeywords` | Palavras que precisam aparecer no título da aba | Claude, ChatGPT, Gemini… |
| `CaptureAllBrowserTabs` | `true` lê qualquer aba | `false` |
| `Terminals` | Terminais onde ele procura a caixa do Claude Code | Windows Terminal, PowerShell, WezTerm… |
| `MinChars` | Tamanho mínimo pra virar prompt | `20` |
| `CaptureClipboard` | Guardar o Ctrl+C | `true` |
| `WipeOnShutdown` | Apagar ao desligar (menos os fixados) | `true` |
| `Theme` | `dark` ou `light` | `dark` |
| `MaxPrompts` / `MaxClips` / `MaxImages` | Limites do histórico | `3000` / `1500` / `80` |
| `Debug` | Grava um `debug.log` dizendo o que ele leu, **sem o texto** | `false` |

## Compilar

Precisa do [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Sai um `dist\PromptRecovery.exe` único, com a interface dentro.

### Como o código está organizado

| Arquivo | O que tem |
|---|---|
| `Capture.cs` | Lê o campo em foco (UI Automation) a cada 400 ms, só nos apps da lista, e a caixa do Claude Code nos terminais |
| `Store.cs` | Separa em prompts e versões, guarda o Ctrl+C, salva criptografado |
| `TrayApp.cs` | Ícone, atalho global, área de transferência, colar no app anterior |
| `MainForm.cs` | Janela que hospeda a interface (WebView2) e conversa com ela por mensagens |
| `ui/` | A interface: HTML, CSS e JS puros, sem build. Vai embutida no `.exe` |
| `Brand.cs` | O ícone, desenhado em código |
| `SelfTest.cs` | Testes da separação de prompts, da leitura do terminal e da criptografia |

### Testes e modo demo

```powershell
# testes da lógica (sai com o número de falhas)
.\dist\PromptRecovery.exe --selftest resultado.txt

# dados de exemplo numa pasta separada, sem tocar no seu histórico
$env:PROMPTRECOVERY_HOME = "$env:TEMP\pr-demo"
.\dist\PromptRecovery.exe --seed-demo
.\dist\PromptRecovery.exe --paused
```

| Opção | O que faz |
|---|---|
| `--tray` | Abre escondido, só no ícone (é como ele inicia com o Windows) |
| `--paused` | Abre com a captura pausada |
| `--selftest <arquivo>` | Roda os testes |
| `--seed-demo` | Cria prompts e cópias de exemplo |
| `--shot <arquivo.png> [js]` | Abre, roda o JS e salva um print da janela (gera as imagens deste README) |
| `--make-icon <pasta>` | Gera `app.ico` e `logo.png` |
| `PROMPTRECOVERY_HOME` | Variável de ambiente que troca a pasta dos dados |

## Limites conhecidos

- Só Windows.
- Lê apps que expõem o texto pela acessibilidade do Windows. Os apps da lista expõem; um app que não expõe fica de fora (o Ctrl+C dele continua sendo guardado).
- Nos terminais, entende a caixa do Claude Code e de CLIs que desenham a caixa do mesmo jeito. Um prompt comum de shell não é guardado.
- Se o app de destino roda como administrador e o PromptRecovery não, o Windows não deixa colar nele. Use Shift+Enter e cole com Ctrl+V.

## Créditos

Fontes [Funnel Sans e Funnel Display](https://fonts.google.com/specimen/Funnel+Sans) e [Geist Mono](https://vercel.com/font) (SIL Open Font License).
Ícones [Remix Icon](https://remixicon.com).
Logos dos serviços de IA: [Lobe Icons](https://github.com/lobehub/lobe-icons) (MIT) e [Simple Icons](https://simpleicons.org) (CC0), em `ui/brands/`.
As marcas pertencem aos seus donos e aparecem só pra identificar de qual app veio cada prompt.

Feito por [Coleoni](https://coleoni.com).
