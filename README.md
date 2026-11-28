# PromptRecovery

Guarda o que você escreve nos apps de IA e tudo o que você copia, pra você nunca mais perder um prompt.
Roda só no seu PC. Nada vai pra internet.

## Usar

- Abra `dist/PromptRecovery.exe`. Ele fica no ícone laranja "P" perto do relógio.
- **Ctrl+Alt+V** (ou clique no ícone) abre a lista. Se Win+Shift+V estiver livre no PC, o atalho é esse.
- Digite pra buscar. As setas escolhem, **Enter** cola direto no app onde você estava e **Shift+Enter** só copia.
- **Alt+← / Alt+→** mostra as versões anteriores do mesmo prompt. "Ver maior versão" vai pra versão mais completa.
- **Ctrl+P** fixa um item, **Del** apaga, **Esc** fecha.
- Selecione um pedaço do texto antes de copiar ou colar se quiser só aquela parte.

## Como ele separa os prompts

Ele lê o texto do campo em foco pela API de acessibilidade do Windows (UI Automation), só nos apps da lista.
**Não é keylogger**: não grava teclas e ignora campos de senha.

- Um prompt é tudo que você escreveu num campo até ele **esvaziar** (porque você enviou, recortou ou apagou)
  ou até você **trocar o texto inteiro** (Ctrl+A e colar outro).
- Se você voltar pra um rascunho antigo (por exemplo, trocando de sessão no Claude), ele continua o mesmo item em vez de duplicar.
- Se você segurou o backspace até apagar tudo, ele sugere o texto de antes de você começar a apagar.

Onde ele lê:
- **Apps:** Claude, ChatGPT, Codex, Cursor, Windsurf, VS Code, Antigravity, Kiro, Trae, Zed, Perplexity, Copilot...
- **Navegadores:** só abas com Claude, ChatGPT, Gemini, Lovable, Bolt, v0, Replit e outras no título.
- **Terminais:** só a caixa de digitar do Claude Code e de CLIs parecidas, o texto entre as duas linhas `────`.
- **Área de transferência:** texto, imagens e arquivos. No caso dos arquivos, guarda o caminho deles.
  Respeita os gerenciadores de senha que marcam a cópia pra ficar fora do histórico.

## Privacidade

- Os dados ficam em `%LOCALAPPDATA%\PromptRecovery\store.dat`, criptografados com a sua conta do Windows (DPAPI).
- Por padrão, **apaga tudo quando o PC desliga ou reinicia**, menos os itens fixados, igual ao Win+V.
  Dá pra desligar isso no menu do ícone.
- "Pausar captura", no menu do ícone ou na barra de baixo, para tudo na hora.

## Configurar

No menu do ícone, **Configurações** abre o `settings.json`. Salve e ele aplica na hora.

| campo | o que faz |
|---|---|
| `Apps` | nomes de processo (sem .exe) que ele lê |
| `Browsers` / `BrowserTitleKeywords` | navegadores e as palavras que precisam aparecer no título da aba |
| `CaptureAllBrowserTabs` | `true` lê qualquer aba |
| `Terminals` | terminais onde ele procura a caixa do Claude Code |
| `MinChars` | tamanho mínimo pra virar prompt (padrão 20) |
| `WipeOnShutdown` | apagar ao desligar (padrão `true`) |
| `CaptureClipboard` | guardar o Ctrl+C |
| `Debug` | `true` grava um `debug.log` dizendo o que ele leu, sem o texto |

"Iniciar com o Windows" fica no menu do ícone.

## Compilar

Precisa do .NET 9 SDK.

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

`PromptRecovery.exe --selftest saida.txt` roda os testes da lógica de separar prompts.
