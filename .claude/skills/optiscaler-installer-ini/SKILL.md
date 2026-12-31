---
name: optiscaler-installer-ini
description: >-
  Contratos e arquitetura do preparador de pacotes (OptiScaler + Streamline), worker de instalação
  transacional, proxies (dxgi/asi/winmm), OptiPatcher, backups deduplicados por SHA-256, perfil universal
  (%APPDATA%/optiscaler_tool) e editor não-destrutivo de OptiScaler.ini. Use ao alterar lógica de negócio,
  instalação, rollback, biblioteca de jogos ou parser TOML/INI.
---

# Pacotes, Instalador Transacional, Perfil Universal e Editor INI — OptiScaler Tools

## 1. Preparação de Pacotes (`Program.cs`, `PreparedPackages.cs`, `Storage.cs`)

- **OptiScaler nightly**: Consulta `optiscaler/OptiScaler-nightly` (incluindo pre-releases), filtra pacotes Windows x64 (`.zip`/`.7z`), baixa em até 8 segmentos HTTP Range com fallback para conexão única e valida tamanho + `digest` SHA-256 quando fornecido.
- **NVIDIA Streamline**: Consulta `NVIDIA-RTX/Streamline`, ignora builds ARM/x86/Linux/debug/symbols, extrai apenas DLLs de produção em `bin/x64` para `source/streamline/` com `.manifest.json` (hashes por DLL) e remove o ZIP do SDK após verificação.
- **Montagem (`output/<nightly>/`)**: Combina o pacote base com `source/dlssenabler/version.dll` (copiado como `OptiScaler/dlss-enabler-headless.dll`), `source/amd_files/*.dll`, `source/streamline/`, salva o template original em `OptiScaler/OptiScaler-Tools.defaults.ini` antes de aplicar o perfil `[ini]` do TOML e grava `instalacao.json` + `OptiScaler-Tools.changelog.md`.

- **DLSS Enabler nos updates (`DlssEnablerDownloads.cs`)**: `UpdateOneGame`/`UpdateAllGames` aplicam a versão mais nova achada na pasta de downloads do Windows (`.dll`/`.zip`, `ProductName` e x64 conferidos), nunca uma mais antiga. Em `TestMode` a pasta real não é lida; usar `DlssEnablerDownloadsOverride`.

## 2. Instalador Transacional e Proxies (`GameInstaller.cs`, `GameManagement.cs`)

- **Worker no mesmo binário**: A instalação roda via `OptiScaler-Tools.exe --setup-worker` com lock por destino (`.optiscaler.lock`), validando que o executável do jogo é PE x64 (`0x8664`) e que nenhum caminho contém links/junções (`ReparsePoint`) ou escape de diretório (`Contained`, `SafeFiles`).
- **Ordem automática de proxy (`SelectProxy`)**:
  1. `dxgi` (`dxgi.dll`)
  2. `asi` (`OptiScaler.asi` + `source/asi_loader/asiloader.dll` instalado como `version.dll`)
  3. `winmm` (`winmm.dll`)
  - `Owned()` verifica se uma DLL existente pertence a uma instalação anterior gerenciada (hash no `OptiScaler-Tools.install.json` ou `OriginalFilename == "OptiScaler.dll"`). Arquivos de outros mods nunca são sobrescritos; se nenhum modo estiver livre, aborta com `E_PROXY_CONFLICT` (exit `51`).
- **OptiPatcher**: Em modo `auto`, lê as regras positivas (`CHECK_UE(...)` e `exeName == ...`, ignorando comentários/macros) do `dllmain.cpp` oficial para executáveis na pasta do jogo. Quando suportado, instala `OptiScaler/plugins/OptiPatcher.asi` e define `[Plugins] LoadAsiPlugins=true`. Se offline, mantém patcher local válido com aviso.
- **Ray Reconstruction (`RayReconstruction.cs`)**: o app só mostra e preserva o `OptiScaler\plugins\OtterRR.asi` ou `openrr-amd.asi` instalado pelo usuário, e não baixa nenhum dos dois. No LMB, a presença de um deles liga `LmbStreamlineGate.asi` (recurso de `src/Native`; acrescenta uma placa NVIDIA só à lista que o `larp_runtime.dll` consulta antes de carregar o Streamline), `StreamlineSpoofing=true` e as overrides `dlss-rr`; sem o plugin, tudo volta. A cada versão nova do LMB, rodar `LmbStreamlineGateTest library <larp_runtime.dll>`. Não ler, baixar ou integrar o OtterRR: o NOTICE dele exclui o Claude.
- **larp-more-better (`LarpMoreBetter.cs`)**: reconhecido por `larp.exe`/`larp-znver5.exe` + `larp-launcher.exe` ou `lmb.toml` na mesma pasta (0.9) ou na pasta acima. Spoofing fica `false` (o LMB gera shaders pelo fabricante da GPU); sem `nvapi64.dll` da NVIDIA, `UseFakenvapi=true` e `LowLatencyOutput=8` (LatencyFleX 2; o Anti-Lag 2 trava os quadros com FG; o LatencyFleX 1, `2`, é a alternativa se a GPU cair). Não usar `LARP_FRAME_CAP` do LMB com LatencyFleX: pelo código, ele multiplica o limite pelos quadros gerados e a entrada é FSR. Com `dlss-enabler-headless.dll` no pacote, o FG fica `nvngxfg`/`auto`/`LmbDlssEnabler`: adaptador de `src/Native` (recurso embutido no EXE, recompilado por `src/Native/Build-Native.ps1`) que preenche `DLSSG.IsRecording` e `DLSSG.EnableInterp`, omitidos pelo LMB, converte `DLSSG.MvecScale` para pixels quando ele vem normalizado (o LMB 0.9 já envia pixels; converter de novo deixa o personagem transparente nos quadros gerados) e corrige profundidade e vetores (`DarnerGuides.h`, igual ao Darner) e repete `DLSSG.Reset` em todo o grupo de quadros gerados. Com `Arturs` direto, nenhum quadro é gerado. Em updates, só valores automáticos mudam. O menu do OptiScaler salva `SpoofHAGS=false` como `auto`, que liga com `nvngxfg`; o update e a abertura da janela (`RepairAdaptedGames`, só com o jogo fechado, com backup) restauram `false` e o adaptador. `lmb.toml` só é gravado em instalação/update sem NVIDIA e com o DLSS Enabler ativo: `AddLmbOverrides` acrescenta apenas chaves ausentes de `[overrides]`, guarda `.optiscaler-tools.bak` e registra as chaves em `lmbOverrides` no manifesto; chave registrada e ausente foi removida pelo usuário e não volta; a desinstalação retira só as linhas próprias inalteradas. `W_LMB_COMPAT` avisa se o INI de uma nightly nova deixar de descrever as opções usadas.
- **Darner (`Darner.cs`)**: reconhecido por `darner.exe` + `darner_native.dll` na mesma pasta (`native\darner.exe`); o `darner.exe` da pasta acima é só o iniciador e é recusado com `E_GAME_EXE`. Nunca alterar executáveis: o Darner é atualizado com frequência e regrava os próprios arquivos em `native`. Spoofing fica `false`. Sem `nvapi64.dll` da NVIDIA: `mods\DarnerDlssInput.dll` e `mods\DarnerReflex.dll` (fontes em `src/Native`, recursos embutidos no EXE), `dlss\nvngx_dlss*.dll` (com `nvngx_dlssd.dll`, para o RR) copiadas do pacote (`nvngx_dlssd.dll` também ao lado do `darner.exe` quando há `OtterRR.asi`, sem trocar um arquivo que o app não instalou), `UseFakenvapi=true`, `LowLatencyOutput=2` (o LatencyFleX 2 derrubou a GPU com 28 envios por quadro) e, com o DLSS Enabler, FG `nvngxfg`/`auto`/`DarnerDlssEnabler`. As DLLs localizam o código pelo significado, sem endereços fixos; a cada versão nova do Darner, rodar `DarnerReflexTest <darner_native.dll>` e `DarnerDlssInputTest library <darner_native.dll>`. Se não reconhecem a versão, não mudam nada e `W_DARNER_MOD` avisa. `RepairAdaptedGames` corrige ao abrir a janela e o `UpdateAllGames` reinstala nos jogos adaptados cujo manifesto sumiu. Escolhas explícitas são mantidas (`W_DARNER_SPOOFING`). O `DarnerDlssEnabler` também corrige profundidade e vetores (`DarnerGuides.hlsl`/`.h`) para o carro não se repetir na rua; ao mudar isso, rodar `DarnerGuidesTest.cpp`. O app não edita o `settings.ini` do Darner.
- **Update de pacotes Path Tracing (`PreparedPackages.cs`)**: `GameUpdateTarget` decide o aviso e a versão. O update vai para o pacote Path Tracing mais novo (`linkedUtc`) do mesmo executável e nunca troca sozinho para a nightly oficial. O seletor lista também as nightlies oficiais preparadas, para voltar de versão.
- **Backups deduplicados e Rollback**:
  - Arquivos cujo SHA-256 já coincide com o destino não são regravados nem duplicados no backup.
  - Originais `< 64 KiB` ficam diretamente na pasta da transação; originais `>= 64 KiB` são comprimidos com gzip uma única vez em `%APPDATA%/optiscaler_tool/.backups/.objects/<sha256>.gz` e referenciados em `compressedOriginals` no `transaction.json`.
  - Em falha durante a instalação, o rollback restaura originais verificando o SHA-256 e remove arquivos novos (`ROLLBACK_OK` / `E_ROLLBACK`).
  - `Remove OptiScaler` percorre o histórico de manifestos/transações (resolvendo junções via `GetFinalPathNameByHandleW` e pastas `legacy-*` renomeadas), restaura originais pré-instalação quando disponíveis, emite `W_BACKUP_MISSING` sem falhar com `DirectoryNotFoundException` caso um backup antigo da cadeia tenha sido removido do disco, remove subpastas `OptiScaler\` vazias e preserva DLLs modificadas externamente com `W_UNINSTALL_MODIFIED`. `Forget game` apenas remove o registro da biblioteca e adiciona a pasta a `ignoredFolders`.

## 3. Perfil Universal Windows (`UserProfile.cs`, `GameLibrary.cs`, `SteamGridArtwork.cs`, `GameTitles.cs`)

- Raiz em produção: `%APPDATA%/optiscaler_tool/` (em `TestMode`: `<Root>/.user-profile` ou `--test-profile`).
- Estrutura por jogo: `<exe-sanitizado>-<hash10>/` com `game.json`, snapshot `OptiScaler.ini`, `installation.json` e `background.cover` manual opcional.
- Raiz compartilhada: índice de jogos + `.bak`, `.artwork/` (imagens SteamGridDB `sgdb-*.cover` deduplicadas por ID), `.backups/`, `.workspaces.txt` (para resolver backups legados de outros diretórios) e `steamgriddb.key` (protegida por `ProtectedData` / Windows DPAPI para o usuário atual).
- Identificação de títulos (`GameTitles.cs`): prioridade para título customizado pelo usuário → manifesto Steam (`steam_appid.txt` / `appmanifest_*.acf`) → jogo SteamGridDB selecionado/cacheado → metadados `FileVersionInfo` → nome limpo do executável (sem sufixos `Win64-Shipping`).

## 4. Configuração TOML e Editor `OptiScaler.ini` (`Configuration.cs`, `EditorWorkflow.cs`, `IniDefaults.cs`)

- **Parser `OptiScaler-Tools.toml`**: Aceita somente tabelas e chaves conhecidas (`[app]`, `[game]`, `[ini]`), strings entre aspas, booleanos e comentários; chaves desconhecidas/duplicadas ou valores inválidos lançam `E_CONFIG` (exit `10`) com número da linha.
- **Edição não-destrutiva de `.ini`**:
  - Alterar apenas as chaves efetivamente modificadas dentro de suas respectivas seções `[Section]`, preservando comentários multi-linha/inline, ordem, espaçamento de linhas intocadas e chaves desconhecidas (`Current: ...`).
  - Sincronizar bidirecionalmente `Quick controls` e `All settings` sem perder edições pendentes ao pesquisar ou trocar de visualização.
  - Sempre criar `.bak` antes de gravar e atualizar o snapshot em `%APPDATA%/optiscaler_tool/` quando o alvo for um jogo registrado (`SnapshotEditedGame`).
  - `Reset to defaults` usa exclusivamente `OptiScaler/OptiScaler-Tools.defaults.ini` da mesma versão/release (nunca mistura defaults de outra release).
  - Bloquear salvamento inline em combinações inválidas (`FGInput=nvngxfg` com `FGOutput` incompatível como `xefg`/`dlssg` nos pacotes oficiais suportados).
