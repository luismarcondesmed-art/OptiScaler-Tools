---
name: optiscaler-dev-test
description: >-
  Procedimento completo para compilar, executar --self-test e --ui-test de forma isolada,
  validar o executável C#/WPF no sandbox do Antigravity e gerar o pacote limpo de código-fonte
  (Export-GitHub.ps1) no projeto OptiScaler Tools. Use ao compilar, rodar testes ou exportar o projeto.
---

# Build Isolado, Testes e Exportação — OptiScaler Tools

O OptiScaler Tools compila diretamente com o `csc.exe` nativo do Windows (.NET Framework 4.8 + WPF), sem `dotnet` SDK externo, NuGet ou `package.json`.

## 1. Compilação de Desenvolvimento + Self-Tests (`--self-test`)

Sempre compile primeiro para um caminho isolado em `work\dev\` usando `-OutputPath`, preservando o `OptiScaler-Tools.exe` principal na raiz do projeto:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/Build.ps1 -OutputPath work/dev/OptiScaler-Tools.dev.exe
```

O que `src/Build.ps1` executa automaticamente:
1. Localiza `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` e as DLLs WPF (`PresentationFramework`, `PresentationCore`, `WindowsBase`, `System.Xaml`).
2. Compila todos os `src/*.cs` embutindo `src/Theme.xaml` (`Theme.xaml`), `src/fixtures/nightly-20261023.json` (`NightlyReleaseFixture.json`) e o ícone `src/assets/app.ico`.
3. Cria um workspace temporário `%TEMP%\ot-<guid>` e executa `--self-test --no-pause --dest "<temp>"`.
4. Grava a saída em `output\.logs\test-results.txt` (e erros em `output\.logs\test-errors.txt`), exibe o resultado e limpa o diretório temporário se os 120+ checks passarem.

> **Sandbox no Antigravity**: `src/Build.ps1`, `--self-test`, `--ui-test` e `src/Export-GitHub.ps1` não usam rede real (usam `FixtureHandler` simulado) e escrevem apenas no workspace e `%TEMP%`, portanto rodam normalmente em **Standard Sandbox Mode (`BypassSandbox: false`)**.

## 2. Testes de Interface WPF (`--ui-test`)

Antes de rodar `--ui-test`, confira `UiTest()` e `HttpClientStateTest()` em `src/Desktop.cs`:
- `UiTest()` posiciona `MainWindow` fora da tela (`Left = -20000, Top = -20000`), valida os temas Harbor (`TestHarborThemes`), navegação Fluent (`TestFluentNavigation`) e captura screenshots das páginas sob `<Root>\src\` (e `AppRoot\src\interface-sidebar-collapsed.png`).
- `--ui-test` cria automaticamente seu próprio workspace temporário isolado em `%TEMP%` (e ignora o `OptiScaler-Tools.toml` pessoal no worker `--test-profile`), validando também zero erros de DataBinding WPF (`PresentationTraceSources.DataBindingSource`):

```powershell
& "$PWD\work\dev\OptiScaler-Tools.dev.exe" --ui-test --no-pause | Out-Host
```

- Quando quiser salvar as 74 capturas PNG de validação visual (temas `dark`/`light` em `1920×1080`, `1440×900` e `1024×768`), informe `--dest` apontando para uma pasta sob `work\`:

```powershell
& "$PWD\work\dev\OptiScaler-Tools.dev.exe" --ui-test --no-pause --dest "$PWD\work\dev\ui-captures" | Out-Host
```

> **Notas sobre PowerShell 5.1 no Windows**:
> - O shell padrão (`powershell.exe` 5.1) não aceita `&&`; encadeie comandos dependentes com `; if ($LASTEXITCODE -eq 0) { ... }` ou `$ErrorActionPreference = 'Stop'`.
> - Sempre faça pipe para `| Out-Host` ao invocar o `.exe` (`winexe`) diretamente no PowerShell para aguardar o término do processo e capturar `$LASTEXITCODE` e logs no console.

## 3. Atualização do Executável Principal (Quando Solicitado)

Somente após `--self-test` e `--ui-test` passarem no binário de desenvolvimento:
1. Preserve o executável anterior se houver mudança relevante:
   ```powershell
   Copy-Item -LiteralPath OptiScaler-Tools.exe -Destination work/OptiScaler-Tools.backup.exe -Force
   ```
2. Compile na raiz:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File src/Build.ps1
   ```

## 4. Exportação Limpa para GitHub (`Export-GitHub.ps1`)

Para gerar `dist/OptiScaler-Tools-GitHub-source.zip` com `MANIFEST.sha256`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/Export-GitHub.ps1
```

- O script usa **allowlist explícita** (`README.md`, `AGENTS.md`, `.gitignore`, `OptiScaler-Tools.example.toml`, `PUBLISHING.md`, `THIRD-PARTY-NOTICES.md`, `src/*.cs|*.xaml|*.ps1`, `src/fixtures`, `src/assets`, `.github`, e os 3 documentos em `docs/`), sanitizando caminhos absolutos locais nos `.md` exportados.
- Nunca adicione DLLs proprietárias, chaves `.key`, `OptiScaler-Tools.toml` pessoal, caches ou binários `.exe` ao pacote exportado.

## 5. Códigos de Saída da CLI

| Código | Significado |
| --- | --- |
| `0` | Concluído com sucesso (avisos são registrados explicitamente) |
| `10` | Erro de configuração (`OptiScaler-Tools.toml`) ou argumentos (`E_CONFIG`) |
| `20–21` | Rede ou integridade/SHA-256 de download (`E_DOWNLOAD_HASH`) |
| `30` | Extração ou pacote indisponível (`E_PACKAGE`) |
| `40` | Formato INI ou combinação incompatível de parâmetros |
| `50–51` | Caminho de jogo inválido/link ou conflito de proxy (`E_PROXY_CONFLICT`) |
| `52` | Permissão negada |
| `53` | Integridade de cópia ou manifesto `source/streamline` alterado (`E_SOURCE_HASH`) |
| `54` | Biblioteca de jogos instalados, importação ou seleção (`E_GAME_LIBRARY`) |
| `55` | `Update all` concluído parcialmente com falhas (`E_BATCH_PARTIAL`) |
| `60–61` | Falha no worker de setup ou binário opcional do patcher |
