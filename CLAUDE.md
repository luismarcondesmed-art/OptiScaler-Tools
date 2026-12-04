# OptiScaler Tools — Claude Code

Regras de design e verificação (fonte única, compartilhada com Codex):
@AGENTS.md

Contexto detalhado de arquitetura e invariantes (escrito para o Antigravity, válido aqui):
@GEMINI.md

## Resumo rápido

- App Windows portátil, **C# / WPF sobre .NET Framework 4.8**, um único `OptiScaler-Tools.exe` compilado com `csc.exe` por `src/Build.ps1`. Sem dotnet SDK, NuGet, React/HTML/CSS/JS ou WebView.
- UI, mensagens de CLI, códigos de evento, logs e asserções de teste sempre em **inglês**; conversas e docs de design podem ser em português.
- Código-fonte e testes em `src/`. `source/`, `output/`, `work/`, `dist/`, `cp2077_rrfork/`, `OptiScaler-FSR-RR-fsr-rr-cp2077/` são dados locais, pacotes ou ports separados — não varrer esses diretórios sem necessidade (são grandes).
- Nunca testar contra jogos reais instalados, nem alterar `%APPDATA%/optiscaler_tool/` real ou baixar pacotes só para validar UI.

## Build e testes

Build isolado + `--self-test` (não sobrescreve o EXE da raiz):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/Build.ps1 -OutputPath work/dev/OptiScaler-Tools.dev.exe
```

Testes de interface WPF (ao mexer em `*Interface*.cs`, `Harbor*.cs`, `Theme.xaml`, editor ou biblioteca):

```powershell
& "$PWD\work\dev\OptiScaler-Tools.dev.exe" --ui-test --no-pause | Out-Host
```

Só recompilar o `OptiScaler-Tools.exe` da raiz quando pedido ou ao concluir uma entrega validada (guardar cópia anterior em `work/`).

## Skills

Os procedimentos detalhados estão em `.claude/skills/` (espelho de `.agents/skills/`):
`optiscaler-dev-test`, `optiscaler-wpf-harbor`, `optiscaler-installer-ini`, `optiscaler-rr-fork`.
Ao editar uma skill, manter as duas cópias em sincronia.
