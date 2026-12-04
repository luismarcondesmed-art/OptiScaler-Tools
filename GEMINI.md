# OptiScaler Tools — Diretrizes do Projeto no Antigravity

Aplicativo Windows portátil em **C# / WPF sobre .NET Framework 4.8** (`OptiScaler-Tools.exe`) para preparar pacotes nightly do OptiScaler + NVIDIA Streamline, gerenciar instalações transacionais em jogos com suporte a canais Path Tracing / FSR Ray Regeneration e editar `OptiScaler.ini` preservando comentários, formatação e backups.

> **Nota sobre precedência**: As diretrizes visuais e de verificação em `AGENTS.md` permanecem integralmente ativas. Para alterações de interface, leia sempre `docs/HARBOR-DESIGN-GUIDE.md`, `docs/PROJECT-BRIEF.md` e `docs/DESIGN-DECISIONS.md`.

## 1. Estrutura do Workspace

- **Raiz do projeto**: `C:\HUB\Dev\Projects\Project_Optiscaler`.
- **Código-fonte e testes (`src/`)**:
  - `Program.cs` & `Desktop.cs`: Entrada `Main` (`[STAThread]`), roteamento CLI/GUI/worker, downloads segmentados com verificação SHA-256, migração legada (`Organize`) e runners `--self-test` / `--ui-test`.
  - `Configuration.cs` & `EditorWorkflow.cs` & `IniDefaults.cs`: Parser estrito `OptiScaler-Tools.toml`, edição não-destrutiva de `OptiScaler.ini`, templates originais (`OptiScaler-Tools.defaults.ini`), sincronização `Quick controls` ↔ `All settings` e validação inline (`NvngxFG`, presets de spoofing e `[FSR-RR]`).
  - `GameInstaller.cs`, `PreparedPackages.cs` & `Storage.cs`: Worker `--setup-worker`, seleção de proxy (`dxgi.dll` → `OptiScaler.asi` + `version.dll` → `winmm.dll`), integração `OptiPatcher`, pacotes Path Tracing (`pathTracingExecutables`), backups deduplicados por SHA-256 em `.backups/.objects/` e rollback/desinstalação segura.
  - `GameLibrary.cs`, `GameManagement.cs`, `UserProfile.cs`, `GameTitles.cs`, `SteamGridArtwork.cs` & `ArtworkCache.cs`: Perfil universal por usuário em `%APPDATA%/optiscaler_tool/`, identificação de títulos reais, busca/cache de artes SteamGridDB (chave protegida com Windows DPAPI) e gerenciamento por jogo / `Update all`.
  - `Interface.cs`, `Theme.xaml`, `HarborTheme.cs`, `HarborRefinements.cs`, `NavigationInterface.cs`, `CompactInterface.cs`, `ApplicationSettingsInterface.cs`, `ArtworkInterface.cs`, `GameTitleInterface.cs`, `KeyboardInterface.cs`, `RayRegenerationInterface.cs` & `ReleaseNotes.cs`: Shell WPF com navegação lateral Fluent (`Expanded` 240 px / `Compact` 72 px abaixo de 1120 DIPs), tokens dinâmicos Harbor (`System` / `Dark` / `Light`) e páginas compactas.
  - `*Tests.cs`: Suíte automatizada de lógica (120+ verificações) e interface WPF (120+ verificações) executada contra fixtures e diretórios temporários isolados.
  - `Build.ps1` & `Export-GitHub.ps1`: Compilação via `csc.exe` do Windows (.NET Framework 4.8) com execução automática de `--self-test`, e exportação limpa de código-fonte com manifesto SHA-256 (`dist/OptiScaler-Tools-GitHub-source.zip`).
- **Recursos locais e saídas (fora do controle de versão)**:
  - `source/`: DLLs locais (`dlssenabler/version.dll`, `amd_files/*.dll`, `asi_loader/asiloader.dll`), `streamline/` extraído e `.cache/`.
  - `output/`: Pacotes preparados (`output/<nightly>/`, `output/path-tracing/<pkg>/`) e logs estruturados (`output/.logs/*.log`, `*.jsonl`, `latest-run.json`).
  - `work/` & `dist/`: Binários de desenvolvimento/comparação, capturas de validação visual e pacotes exportados.
- **Port C++/HLSL de FSR Ray Regeneration**:
  - `cp2077_rrfork/`: Port do tradutor DLSS-RR → AMD FSR Ray Regeneration 1.1 sobre OptiScaler 10 (`port/`), documentação técnica (`README.md`, `ANALISE-RR.md`, `ANALISE-MFG.md`, `VALIDACAO.md`) e pacotes prontos em `cp2077_rrfork/output/`.
  - `OptiScaler-FSR-RR-fsr-rr-cp2077/`: Repositório de referência do fork upstream (`FORK-NOTICE.md`, GPL-3.0).

## 2. Invariantes e Contratos Inegociáveis

1. **Stack nativa e portabilidade**: Manter executável único Windows C# / WPF sobre .NET Framework 4.8 compilado por `csc.exe` (`src/Build.ps1`). **Proibido** introduzir React, HTML/CSS/JS, WebView ou dependências externas de UI no aplicativo.
2. **Idioma da aplicação**: Toda a UI, mensagens de CLI, códigos de erro/evento, logs novos e asserções de teste permanecem estritamente em **inglês** (`en-US` / invariant), mesmo que documentos de design e conversas estejam em português.
3. **Proteção de instalações e perfil real**:
   - **Jamais** executar testes, capturas visuais ou validações contra jogos reais instalados, nem baixar pacotes online apenas para testar UI.
   - Em builds de validação, usar sempre `-OutputPath` apontando para `work\` (ex.: `work\dev\OptiScaler-Tools.dev.exe`) para não sobrescrever `OptiScaler-Tools.exe` na raiz antes da validação completa.
   - Isolar `--self-test` e `--ui-test` com diretórios temporários (`--dest`), mantendo `%APPDATA%/optiscaler_tool/` intacto (`TestMode` redireciona perfil e tema de teste).
4. **Integridade transacional e backups**:
   - Nunca sobrescrever DLLs pertencentes ao próprio jogo ou a outros mods (`Owned()` / `E_PROXY_CONFLICT`).
   - Preservar o armazenamento deduplicado em `.backups/.objects/<sha256>.gz` (>= 64 KiB) e `transaction.json`, bem como a rastreabilidade de workspaces legados em `%APPDATA%/optiscaler_tool/.workspaces.txt`.
   - No editor `.ini`, alterar somente chaves editadas dentro de suas seções originais, mantendo comentários multi-linha/inline, linhas não tocadas e backup `.bak`.
5. **Segurança de caminhos e credenciais**:
   - Rejeitar junções/reparse points e path traversal dentro de pacotes e pastas de destino (`SafeFiles`, `Contained`, `Child`).
   - Manter a chave da API SteamGridDB protegida via Windows DPAPI (`steamgriddb.key`) fora do repositório e da serialização de perfis; limpar da memória/UI ao ocultar.

## 3. Padrões de Interface Harbor v2.1 + Fluent WPF

- **Cinco destinos de primeiro nível** na sidebar (`Games`: `Installed games` `Alt+1`, `Install a game` `Alt+3`; `Tools`: `Package updates` `Alt+2`, `Configuration` `Alt+4`, `Activity logs` `Alt+5`) + `Settings` no rodapé e alternância do painel via botão ou `Ctrl+B`.
- **Temas dinâmicos**: Suportar `System`, `Dark` e `Light` sem congelar brushes compartilhados em templates WPF (usar `SetResourceReference` / `DynamicResource` para evitar exceções de `Freezable` somente leitura).
- **Superfícies e contraste**: Superfícies estruturais sólidas e neutras nas telas operacionais; arte real sem lavagem cinza/blur na biblioteca de jogos; ação primária neutra de alto contraste; janela mínima `1024×700` DIPs.
- **Evidência honesta**: Atualizar `docs/DESIGN-DECISIONS.md` com resultados reais e limitações explícitas; nunca declarar verificações não executadas como aprovadas.

## 4. Skills do Workspace (`.agents/skills/`)

- `optiscaler-dev-test`: Compilação isolada (`src/Build.ps1 -OutputPath`), execução de `--self-test` e `--ui-test` no Antigravity e exportação limpa para GitHub (`src/Export-GitHub.ps1`).
- `optiscaler-wpf-harbor`: Guia de temas dinâmicos WPF, navegação Fluent, acessibilidade (`AutomationProperties`), atalhos e validação Harbor (seção 14.4).
- `optiscaler-installer-ini`: Regras do motor de pacotes, worker de instalação, proxies, backups deduplicados, perfil universal `%APPDATA%/optiscaler_tool/` e editor `.ini`.
- `optiscaler-rr-fork`: Manutenção e empacotamento do port C++/HLSL de FSR Ray Regeneration (`cp2077_rrfork/`), manifesto `pathTracingExecutables` e diagnósticos `[FSR-RR]` / MFG.

## 5. Verificação Obrigatória após Alterações

1. **Build isolado + suíte lógica (`--self-test`)**:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File src/Build.ps1 -OutputPath work/dev/OptiScaler-Tools.dev.exe
   ```
2. **Suíte WPF e regressão visual/acessível (`--ui-test`)** (sempre que tocar em `src/*Interface*.cs`, `Harbor*.cs`, `Theme.xaml` ou fluxos do editor/biblioteca — executa de forma 100% auto-isolada em `%TEMP%`, ou grava as 74 capturas de validação em `<dest>\src` quando `--dest` é informado):
   ```powershell
   & "$PWD\work\dev\OptiScaler-Tools.dev.exe" --ui-test --no-pause | Out-Host
   ```
3. Somente atualizar o binário principal (`OptiScaler-Tools.exe` na raiz) quando solicitado ou ao concluir uma entrega validada, preservando cópia anterior em `work/` se aplicável.
