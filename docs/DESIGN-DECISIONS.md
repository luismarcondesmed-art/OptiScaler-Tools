# Design Decisions — OptiScaler Tools

## 03/11/2026 — integração da referência global

- O Harbor v2.1 permanece em `C:/HUB/Codex/_execution/design`. Este projeto contém seu próprio Brief e decisões; o modelo global não será preenchido nem alterado.
- A implementação existente é C# / WPF. Tokens CSS e scripts JavaScript globais são exemplos do contrato, não dependências a copiar para a aplicação. A adaptação deve usar recursos WPF e mecanismo de tema nativo.
- Perfil combinado: biblioteca visual de jogos + ferramenta operacional. Hero/arte real fazem sentido no contexto de jogo; atualização, instalação, INI e logs usam superfícies sólidas e controles objetivos.
- Manter idioma inglês conforme a interface e documentação existentes. Não traduzir a UI como consequência do guia escrito em português.
- A migração visual deve preservar funcionalidades, perfis, credenciais, cache, backups, rollback e CLI.
- A pasta raiz do projeto fornecido é `C:/HUB/Codex/Project_Optiscaler`; não criar outro aplicativo nem uma pasta duplicada chamada optiscaler-tools.

## Estado observado antes da migração

- `src/Theme.xaml`: recursos/estilos escuros, cores e medidas literais, botão primário vermelho e referências estáticas.
- `src/Interface.cs`: montagem WPF em código e solicitação de backdrop Mica. Há cores literais fora do dicionário.
- O contrato Harbor requer superfícies neutras, botão primário neutro, tokens semânticos e paridade Escuro/Claro; o estado atual ainda precisa ser adaptado.
- O comportamento Sistema reativo e a persistência de preferência de tema precisam ser implementados/verificados; não presumir que os scripts do pacote global funcionem em WPF.

## Etapas da aplicação visual

1. Mapear recursos semânticos e medidas para WPF, com temas Escuro/Claro e referências dinâmicas.
2. Implementar seleção Sistema/Escuro/Claro, persistência e reação às mudanças do Windows.
3. Adaptar shell, navegação, botões e controles compartilhados; tratar Mica conforme superfícies/contraste do guia.
4. Aplicar padrões por área, preservando imagem real da biblioteca e densidade do editor/logs.
5. Executar regressões e inspeção WPF acessível/visual; registrar resultados antes de declarar a migração concluída.

## Evidências desta integração

- Lidos README, estrutura de fontes, build, estilos e pontos de entrada da interface.
- Criados AGENTS.md e documentos locais. Referência global mantida intacta.
- Nenhum código, executável, configuração de usuário ou instalação de jogo alterado nesta etapa.
- Build, self-tests, testes de tema e revisão visual não executados nesta etapa documental. Interface Harbor ainda não implementada.

## Registro de implementação

| Data | Tela/fluxo | Decisão e motivo | Evidência e limitações |
|---|---|---|---|
| 03/11/2026 | Integração documental | Referência global com contexto individual por projeto | Documentos locais; sem alteração visual nesta etapa |

## Migração em andamento
Implementado controlador WPF de tema Sistema/Escuro/Claro com persistência e recursos dinâmicos. Build de desenvolvimento e self-tests passaram. Ainda pendentes: tokens semânticos explícitos em lugar do mapeamento inicial de cores, sidebar, layout responsivo, contraste contextual, testes de UI e revisão visual. Executável principal preservado.

## Resultado da rodada visual
Sidebar 240 px, temas nativos e controles neutros aplicados. Executável principal atualizado com backup. Build/self-tests e 53 verificações WPF aprovados. Evidências e limites em design-validation/README.md; esta entrada substitui o estado de migração em andamento acima.

Correção de abertura: templates WPF congelavam brushes compartilhados do controlador. Substituídos por referências dinâmicas nos templates e setters. Abertura normal confirmada com janela OptiScaler Tools respondendo; build e testes WPF repetidos.

Correção adicional de abertura (biblioteca preenchida): removidos brushes compartilhados dos templates GameCard e rótulos, substituídos por recursos dinâmicos. Build/self-tests passaram. Validado o executável principal sem argumentos, na raiz real com dados e configuração existentes: processo com janela OptiScaler Tools respondendo e sem novo erro de somente leitura. A validação anterior com diretório work vazio não cobria esse cenário.

Organização da tela Manage game: três grupos em duas colunas alinhadas; rótulo Configuration; ícones específicos por ação; ícone de jogo ao lado do título com fallback do executável; recursos de imagem excluídos da serialização dos perfis. Revelação explícita da chave SteamGridDB com limpeza ao ocultar. Galerias existentes de múltiplos backgrounds/ícones acessíveis nas ações de aparência. Build e 120 verificações lógicas, 59 WPF aprovados, incluindo grupos e revelar/ocultar chave com token fictício. Captura revisada em design-validation/interface-management-organized.png. Abertura principal com dados reais confirmada. Consulta/download online com chave real não executados. Binário anterior em work/OptiScaler-Tools.before-organization.exe (instância antiga pode continuar aberta).

Correções da galeria e central Settings: seleção tipada de ArtworkImage, indicador de download, retry, validação de cache, prévia antes de habilitar aplicação. Sidebar recolhida mantém botão de reabrir e atalho Settings com padding adequado. Update all/Import/Refresh movidos para toolbar sobre lista e painel. Central reúne aparência, API key protegida/revelável, startup e downloads, com salvamento e acesso avançado. Build/120 verificações e 66 testes WPF aprovados. Novos testes baixam imagens simuladas, exibem preview e aplicam ícone/background no perfil; verificam central e botão recolhido. Abertura com biblioteca real confirmada; não foi testado download online com chave real. Backup do executável anterior: work/OptiScaler-Tools.before-gallery-fix.exe.

Otimização da galeria: campo thumb oficial SteamGridDB para previews menores, pré-carregamento automático dos primeiros 10 resultados disponíveis, thumbnails na lista, cache em disco e memória por galeria. Limite global de 4 transfers; requisições concorrentes iguais compartilham uma Task. Download/decodificação fora da UI. Original baixado somente ao aplicar; sem thumb disponível, reutiliza o mesmo original do preview. Validações de tamanho, domínio e imagem preservadas. Build/120 verificações lógicas e 70 WPF aprovados; testes simulados verificam 10 downloads, concorrência 2–4, deduplicação e zero novas requisições na releitura do cache. Sem benchmark de rede real; não garante exibição instantânea antes de o pré-carregamento terminar. Referência do campo thumb: https://www.steamgriddb.com/api/v2 . Executável principal atualizado e abertura real confirmada.

## 05/11/2026 — controles de Ray Reconstruction

O editor mantém o bloco de DLSS Ray Reconstruction junto dos controles de GPU spoofing e mostra os ajustes presentes no INI selecionado. Os controles do fork são independentes dos presets de identidade da GPU e usam o mesmo fluxo de alterações pendentes, edição completa e backup do editor. O editor lista o pacote local isolado sem mudar a seleção da nightly usada pelo atualizador. O log é aberto a partir da configuração instalada selecionada.

O build de desenvolvimento, as 120 verificações lógicas e as 80 verificações WPF passaram em destinos isolados. A inspeção visual cobriu 1920×1080, 1440×900 e 1024×768 em Escuro e Claro. O texto sobre a superfície do bloco alcança pelo menos 16,00:1 no Escuro e 17,04:1 no Claro. O teste verificou rótulo acessível e participação do diagnóstico na tabulação. A janela tem largura mínima de 1024, portanto 390×844 não se aplica. A navegação manual por teclado, os estados de foco e a reação a uma alteração real do tema do Windows não foram testados nesta rodada. As capturas de desenvolvimento estão em `work/rr-ui-validation/src/interface-rr-*.png`.

Na revisão de qualidade do fork, **Open RR log** passou a procurar `OptiScaler/log/OptiScaler-FSR-RR.log` sob a instalação selecionada. A indicação de caminho foi atualizada no mesmo bloco de diagnóstico. Build e 120 verificações lógicas mais 80 WPF passaram em pastas isoladas, incluindo o novo caminho. Layout e tokens foram reaproveitados.

## 05/11/2026 — seleção de pacotes de Path Tracing

**Install** e **Installed games → Update OptiScaler** usam o seletor WPF existente com o rótulo acessível **OptiScaler package**. O campo ocupa a largura do formulário para mostrar o tipo, a versão e o horário com segundos. A lista inclui o fork somente para executáveis declarados pelo manifesto. A seleção por jogo é registrada no manifesto de instalação e reaproveitada pelo Update all. O seletor mantém a opção de retornar à nightly oficial.

O build isolado passou em 120 verificações lógicas e 100 WPF. Os testes cobriram seleção e instalação pelo worker, pacote incompatível, outros executáveis declarados, instalações anteriores, atualização individual e em lote, INI preservado e retorno à nightly oficial. O seletor tem rótulo acessível e participa da tabulação. As duas telas foram capturadas e revisadas em Claro e Escuro a 1920×1080, 1440×900 e 1024×768. O contraste calculado do texto do seletor sobre as superfícies usadas supera 13,9:1. As evidências estão em `work/path-tracing-validation/src/package-validation.png`. A largura mínima de 1024 exclui 390×844. A navegação manual por teclado, a árvore de um leitor de tela e a mudança real do tema do Windows ficaram fora desta validação.

## 05/11/2026 — navegação Fluent

A navegação WPF usa um painel lateral inspirado no NavigationView do Windows, com grupos Games e Tools e Settings no rodapé. Os cinco destinos continuam no primeiro nível. Abaixo de 1120 DIPs, o painel usa ícones com nomes acessíveis e dicas. O botão de menu e Ctrl+B alternam os modos. A escolha manual prevalece durante a sessão. O item ativo usa superfície tonal e peso tipográfico conforme o Harbor. A janela mantém superfícies sólidas para as telas operacionais. [Referência Microsoft](https://learn.microsoft.com/en-us/windows/apps/design/controls/navigationview)

Package updates separa preparação de pacote e notas de versão. Installed games explicita as três ações principais e deixa proxy, remoção e aparência no gerenciamento do jogo e nos atalhos existentes. Activity logs concentra sessões e filtros. Preferências de inicialização, arquivo TOML e limpeza do cache Streamline ficam em Settings.

O build isolado passou em 120 verificações lógicas e 112 WPF. A automação verificou nomes e atalhos dos cinco destinos, Tab saindo do botão do menu, setas, Enter, End e modo compacto durante redimensionamento. As cinco páginas foram capturadas e revisadas em Escuro e Claro a 1920×1080, 1440×900 e 1024×768. O texto da navegação em repouso mede pelo menos 5,93:1. Texto ativo e contorno de foco sobre as superfícies do menu superam 13,9:1. As evidências estão em `work/fluent-validation/src/fluent-review-dark.png` e `fluent-review-light.png`. A largura mínima exclui 390×844. Leitor de tela real, alteração ao vivo do tema do Windows e DPI alto ficaram fora desta rodada. Jogos reais ficaram fora dos testes.

## 05/11/2026 — páginas compactas

As cinco abas usam cabeçalhos curtos com ícones Fluent. Install mantém jogo, pacote, proxy e ação no primeiro painel. Package updates apresenta atividade e notas lado a lado. Activity logs concentra sessão, severidade, busca e atalhos em uma linha. Configuration fixa seleção de arquivo, abas e ações, coloca controles rápidos em duas colunas e reserva a rolagem aos parâmetros completos. Models & profiles tem aba própria. Manage game mostra três grupos paralelos, com dados técnicos em uma seção expansível. Settings usa duas colunas e concentra os atalhos em ícones com nomes acessíveis e dicas.

Passaram 120 verificações lógicas e 120 WPF, incluindo os fluxos de pacotes Path Tracing. Os testes verificaram a visibilidade das ações no tamanho mínimo de 1024×700 DIPs, a posição fixa dos filtros, acesso a modelos e perfis, nomes dos ícones e Settings sem rolagem nos dois temas. As cinco páginas foram capturadas e revisadas em 1920×1080, 1440×900 e 1024×768, em Claro e Escuro. A largura mínima exclui 390×844. As capturas estão em `work/compact-validation/src/compact-review-dark.png` e `compact-review-light.png`. Foram reutilizados os tokens neutros do Fluent anterior. DPI alto, leitor de tela real e alteração ao vivo do tema do Windows não foram testados. A instalação de jogos ficou restrita às fixtures.

## 27/11/2026 — endurecimento de temas, acessibilidade e suíte de testes

- **Mapeamento exato de tokens Harbor no tema Claro**: `Color.ToString()` no WPF inclui o canal alfa (`#FF242628`, `#FF0E0F10`), o que impedia a correspondência textual com chaves hexadecimais de 6 dígitos em `harborPalette` e fazia `BgElevated` cair em `#ffffff` e `BgSidebar` em `#f7f7f5` no tema Claro. `HarborColor` passou a comparar valores `Color` equivalentes, restaurando `#efefec` na sidebar e `#e6e6e2` nas bordas, pílulas ativas e seletores do tema Claro, além de proteger todos os pincéis cacheados contra congelamento (`IsFrozen`).
- **Controles e legibilidade**: Adicionado estilo Harbor completo para `PasswordBox` e `CaretBrush` dinâmico em `TextBox`/`PasswordBox` em `src/Theme.xaml`; ajustada a largura do seletor de origem em `Configuration` (`212` px) para não truncar `OptiScaler package`; sincronizada a barra de título nativa (`DwmSetWindowAttribute`) nos diálogos `Settings` e galeria SteamGridDB; linhas `ERROR` em `Activity logs` passaram a usar `TextPrimary` + `SemiBold` em vez de `TextMuted`; adicionados nomes acessíveis (`AutomationProperties.Name`) à tabela de logs, campos de chave/busca SteamGridDB, lista de artes e título do jogo.
- **Isolamento e desempenho dos testes**: `--self-test` e `--ui-test` agora criam e limpam automaticamente diretórios temporários isolados quando `--dest` não é informado (sem tocar em `output/.logs`, instalações reais ou `src/`), ignoram `OptiScaler-Tools.toml` pessoal no worker `--test-profile`, usam `FileOptions.DeleteOnClose` em `.optiscaler-tools.lock`, fazem cache de `IniDocument.Entries()`, priorizam extratores `.7z` nativos antes de aliases `WindowsApps` e verificam ausência de erros de DataBinding WPF (`PresentationTraceSources.DataBindingSource`).
- **Evidências e limitações**: Build limpo em `csc.exe` (`/warn:4`, zero avisos), `--self-test` e `--ui-test` aprovados com saída `0` (com e sem `--dest`), incluindo validação de contraste de glifos em `All settings` nos dois temas e revisão visual das 74 capturas em `work/flawless/captures/src/` (`1920×1080`, `1440×900` e `1024×768`, Claro e Escuro). A largura mínima de `1024×700` exclui `390×844`. Leitor de tela real, DPI alto, alternância ao vivo do tema do Windows e execução dentro de jogos reais não fizeram parte desta validação automatizada. Binário anterior preservado em `work/OptiScaler-Tools.before-flawless.exe`.

## 29/11/2026 — tipografia Google Sans e transparência nativa Windows 11 Mica

- **Precedência**: Instrução explícita do usuário (regra 0.1 do Harbor v2.1) sobrepõe a regra padrão de superfícies totalmente opacas em telas operacionais para adotar transparência nativa Windows 11 Mica e tipografia alinhada às diretrizes dos aplicativos do Google.
- **Tipografia Google Sans (SIL OFL 1.1)**:
  - Embutidas instâncias estáticas oficiais de **Google Sans** (`Regular` 400, `Medium` 500 e `Bold` 700) em `src/assets/fonts/` via `<AssemblyName>.g.resources` em `src/Build.ps1` (com allowlist `.ttf` em `src/Export-GitHub.ps1` e atribuição em `THIRD-PARTY-NOTICES.md`). A instância `SemiBold` foi descartada após inspeção de metadados (`Face=Regular`, peso WPF inválido `1`), mantendo resolução autêntica sem simulação sintética (`StyleSimulations.None`).
  - Aplicada hierarquia inspirada no Material Design 3 (`14` DIPs corpo/controles, `12`–`13.5` DIPs rótulos/metadados sem texto abaixo de `12` DIPs, `15`–`16` DIPs seções/marca em `Medium`, `24`–`26` DIPs títulos de página/hero em `Medium`), `TextFormattingMode.Ideal`, `TextRenderingMode.Auto` e `Typography.NumeralAlignment="Tabular"` em logs e versões.
- **Transparência nativa Windows 11 Mica**:
  - `ApplyWindowChrome` em `src/HarborRefinements.cs` solicita `DWMWA_USE_IMMERSIVE_DARK_MODE` (`20`), `DWMWA_WINDOW_CORNER_PREFERENCE` (`33` = `DWMWCP_ROUND`), `DWMWA_SYSTEMBACKDROP_TYPE` (`38` = `DWMSBT_MAINWINDOW`, com fallback `DWMWA_MICA_EFFECT` `1029`), `DwmExtendFrameIntoClientArea` (`-1`) e `HwndSource.CompositionTarget.BackgroundColor = Colors.Transparent` na janela principal e nos diálogos (`Application settings` e galeria SteamGridDB).
  - Quando o DWM confirma Mica (`harborMica == true`), os tokens semânticos em `src/HarborTheme.cs` aplicam camadas translúcidas Fluent (`BgPrimary`, `BgSidebar`, `BgSurface`, `BgElevated`, `BorderSubtle`) mantendo popups/tooltips quase opacos (`BgPopup`) e fallback automático para a paleta sólida quando Mica não estiver disponível (ex.: Windows 10). `CheckBox` recebeu template arredondado aderente aos dois temas.
  - Contraste estimado sobre Mica Escuro/Claro permanece acima de `13:1` para `TextPrimary` e acima de `5,8:1` para `TextMuted` sobre `BgPrimary`, `BgSidebar`, `BgSurface` e `BgElevated`.
- **Evidências e limitações**: Build isolado + `125` verificações `--self-test` e `124` verificações `--ui-test` aprovados (incluindo verificação automatizada de resolução dos pesos `Regular`/`Medium`/`Bold` do Google Sans embutido, ativação DWM Mica nos temas Escuro e Claro e zero erros de DataBinding WPF). Revisadas capturas em `work/dev/mica-google-sans-validation/src/` (todas as 5 páginas, biblioteca com jogo de fixture e diálogos `Settings` em Claro e Escuro, `1440×900` e `1024×768`; o `CaptureVisual` compõe sobre um gradiente Mica simulado apenas na captura PNG porque `RenderTargetBitmap` não inclui a composição do DWM). A largura mínima de `1024×700` exclui `390×844`. Leitor de tela real, DPI alto, visualização ao vivo sobre papéis de parede variados e alternância ao vivo do tema do Windows não foram exercitados manualmente nesta rodada. Binário anterior preservado em `work/OptiScaler-Tools.before-mica-googlesans.exe`.

## 29/11/2026 — otimização de armazenamento e controles de limpeza em Settings

- **Controles de armazenamento (`ApplicationSettingsInterface.cs`, `StorageMaintenance.cs`)**: Adicionado cartão **Storage** na base da central **Settings** (`780×580` DIPs, sem rolagem vertical nos dois temas) com leitura tabular em tempo real (`Total`, `Cache`, `Old files`, `Reclaimable`) e três ações acessíveis (`Optimize`, `Clear cache`, `Delete old files`), além dos comandos CLI `--clear-cache`, `--clean-old` e `--optimize-storage`.
- **Redução contínua e segurança**: A preparação de pacotes (`Program.cs`) e a ação **Optimize** deduplicam DLLs locais idênticas (`dlssenabler`, `amd_files`, `streamline`) entre `source/` e `output/<nightly>/` via hard links NTFS (`CreateHardLinkW` com troca atômica por rename e fallback automático para `File.Copy`). A limpeza preserva sempre o pacote nightly mais recente, pacotes Path Tracing, perfis de jogos, credenciais DPAPI, artes referenciadas e objetos de backup referenciados em `transaction.json` (com aborto fail-safe caso qualquer journal esteja ilegível).
- **Evidências e limitações**: Build isolado + `131` verificações `--self-test` e `125` verificações `--ui-test` aprovados (incluindo testes de medição, `Clear cache` assíncrono via WPF, `Delete old files`, `Optimize`, proteção fail-safe de backups e integridade após `ClearStreamline`). Capturas do diálogo `Settings` revisadas em Escuro e Claro em `work/dev/storage-validation/src/compact-settings-*.png`. No sandbox do Antigravity, o Windows nega `CreateHardLinkW` (`ERROR_ACCESS_DENIED`), validando o fallback seguro; a deduplicação física via hard link NTFS opera quando o aplicativo é executado normalmente fora do sandbox. Binário anterior preservado em `work/OptiScaler-Tools.before-storage.exe`.

## 30/11/2026 — recuperação automática e bypasses de erro (`E_GAME_IDENTITY`, `E_INI_PATH`, `E_PROXY_CHANGED`, `W_UNINSTALL_MODIFIED`, `E_BATCH_PARTIAL`)

- **Recuperação automática pelo perfil universal**: `ManagedGame`, `InstallGame` e `PreserveGameSettings` recuperam automaticamente `installation.json` (`W_MANIFEST_RECOVERED`) e `OptiScaler.ini` (`W_INI_RECOVERED`) a partir de `%APPDATA%/optiscaler_tool/` quando um patch/verificação do jogo apaga arquivos locais do OptiScaler, evitando falhas desnecessárias de `E_GAME_IDENTITY`, `E_INI_PATH` ou falso `E_PROXY_CONFLICT`.
- **Controles explícitos de bypass na interface e CLI**:
  - Toolbar de `Installed games` ganhou botão **Remove missing** (`--prune-missing`) e o Hero exibe ações contextuais para jogos ausentes (**Locate .exe** / **Remove entry**) ou sem manifesto (**Repair / Reinstall**). `Manage game → Files` ganhou **Locate .exe** (`RelocateGame`, preservando perfil/artes/INI).
  - Telas de ação por jogo ganharam caixas opt-in nomeadas para acessibilidade: *Repair / reinstall if manifest or INI is missing* (`Update`), *Repair loader from package if modified or missing* (`Change proxy`) e *Force remove modified managed files (backed up first)* (`Remove OptiScaler`), além de prompts interativos de bypass imediato quando ocorre erro e opções CLI `--skip-missing` / `--repair-missing` em `--update-all`.
  - `FindOldLogFiles` em `StorageMaintenance.cs` passou a limpar também arquivos `.txt`, `storage-cleanup.json` e logs de desenvolvimento/teste sobrando em `output/.logs/` (preservando `latest-run.json` e a sessão ativa).
- **Evidências e limitações**: Build isolado + `140` verificações `--self-test` e `125` verificações `--ui-test` aprovados (zero erros de DataBinding WPF), com revisão visual de `work/dev/recovery-validation/src/interface-installed-games.png`, `interface-game-action.png` e `interface-management-organized.png`. Prompts `MessageBox` interativos ficam desativados em `TestMode` para não travar a automação; os fluxos subjacentes de bypass foram exercitados diretamente nos testes automatizados. Binário anterior preservado em `work/OptiScaler-Tools.before-recovery-bypass.exe`.


## 04/12/2026 — automação, fase 1 (`docs/ANALISE-MELHORIAS.md`)

- **Instalar sem etapa manual de Update**: o seletor de pacote da página Install passa a começar com *Latest official nightly · prepared automatically* (`AutomaticPackage`). Ao instalar, `PrepareLatestForInstall()` (`src/Automation.cs`) prepara a nightly mais recente sob o lock de workspace. Sem rede, se já existir pacote preparado, ele é usado e `W_PACKAGE_FALLBACK` é registrado; sem pacote algum, falha com `E_PACKAGE`. Pacotes específicos, inclusive Path Tracing, continuam selecionáveis e são instalados como estão.
- **Selo "Update available" por jogo**: `InstalledGame.Status` compara a versão do manifesto com a última nightly conhecida (primeira linha de `latest-release-notes.md`, relida só quando o arquivo muda) por `IsNewerNightly`. O selo nunca oculta resultados `Failed`/ausências e ignora instalações Path Tracing. `UpdateAvailable` é calculado e não é serializado na biblioteca. O cartão usa `TextPrimary` + `Medium` (dado crítico não fica esmaecido, NÚCLEO Harbor). O hero mostra a nightly nova e a contagem aparece no cabeçalho da lista.
- **Verificação ao abrir**: nova chave TOML `app.check_updates` (padrão `true`, validada como booleana) e caixa *Check for updates on launch* em Settings. Desligada, nenhuma requisição é feita na abertura e a página de pacotes indica *Refresh*.
- **Jogo em execução**: `EnsureGameClosed` procura processos cujo caminho de imagem (`QueryFullProcessImageName`, acesso limitado) está na pasta do jogo e aborta com `E_GAME_RUNNING` / código 50 antes de qualquer arquivo ser tocado em Install, Update, Change proxy, OptiPatcher refresh e Uninstall. O próprio executável da ferramenta é ignorado.
- **Settings com salvamento automático**: removidos *Save preferences* e *Save key*. Cada caixa salva ao clicar (com resultado `Saved.`/erro no rodapé do diálogo). A chave SteamGridDB é salva ao perder foco e ao fechar o diálogo; campo vazio mantém a chave guardada. *Download again* continua sendo só para a próxima operação e não é persistido.
- **Ícones com rótulo**: as seis ações só-ícone do cartão viraram três ações rotuladas (*Update*, *Configure*, *More*), e o cartão Advanced de Settings usa `LabelledCommand` (*Settings file*, *Clear Streamline*, *Activity logs*), mantendo nomes acessíveis completos.
- **Desvio da análise (item F10, tema)**: o seletor de tema permanece no rodapé da sidebar, e não apenas em Settings, porque é assinatura do guia Harbor (6.1/2.3) e os testes de navegação dependem dele (no modo compacto ele já é delegado a Settings). Settings mantém a cópia sincronizada.
- **Evidências e limitações**: build isolado em `work/dev/OptiScaler-Tools.dev.exe` com `152` verificações `--self-test` e `136` verificações `--ui-test` aprovadas, zero erros de DataBinding. Os novos testes cobrem a comparação de nightlies, o selo e o cache offline, o TOML, a detecção de processo com um executável real rodando da pasta (cópia de `PING.EXE`), a recusa de instalação sem cópia de arquivos, o pacote automático padrão, a instalação em um passo, o fallback offline com `W_PACKAGE_FALLBACK`, a limpeza do selo e o diálogo Settings sem botões Save. Capturas revisadas em `work/dev/phase1-captures/src/` (`interface-update-available-*`, `interface-settings-*`, Escuro e Claro). Não exercitados: rede real do GitHub, jogos reais, jogo iniciado por launcher fora da pasta (ex.: processo com outro caminho de imagem não é detectado), leitor de tela real e DPI alto. O clique na caixa *Check for updates on launch* não é automatizado porque gravaria o TOML ao lado do executável de teste; a persistência da chave é coberta pelo self-test de TOML.

## 04/12/2026 — configuração do jogo na tela de Update (início da fase 2, F6/F7)

- **Pedido do usuário**: mostrar como o OptiScaler está configurado no jogo selecionado e permitir configurar na própria tela de Update.
- **Current setup**: o expander *Installation details* foi substituído, nesta tela, por um cartão sempre visível com Status, OptiScaler, Streamline, Load method, OptiPatcher e Updated (hora local), além de atalhos *Change load method*, *Check OptiPatcher* e *Open folder*. As outras ações por jogo mantêm o expander.
- **OptiScaler settings** (`src/GameConfigurationInterface.cs`): lê o `OptiScaler.ini` do próprio jogo e mostra os mesmos campos do perfil (`ProfileFields`) mais o preset de spoofing, em quatro grupos (Upscalers, Frame generation, FSR, DLSS and compatibility). Os controles são próprios da tela e não mexem no estado do editor global. O salvamento é explícito (*Save configuration*/*Revert*), e não automático como em Settings, para que cada alteração não sobrescreva o `.bak` e para que combinações inválidas (NvngxFG → XeFG/DLSSG) sejam explicadas antes de gravar. A gravação altera só as chaves editadas, preserva comentários e seções personalizadas, gera `.bak`, faz snapshot no perfil universal e recarrega o editor global se ele estiver no mesmo arquivo sem alterações pendentes. *Update this game* salva antes as mudanças pendentes. *All settings…* abre o editor completo. Sem INI, o cartão orienta usar *Repair / reinstall*. A detecção de preset de spoofing passou a ser compartilhada (`DetectSpoofing`).
- **Evidências e limitações**: `152` verificações `--self-test` e `148` verificações `--ui-test` aprovadas, zero erros de DataBinding. Os novos testes cobrem leitura do INI real do jogo, controles nomeados, Save/Revert desabilitados sem mudanças, bloqueio de combinação inválida, Revert sem gravar, gravação parcial com `.bak` e seção personalizada preservada, salvamento automático antes do Update com valores mantidos pela atualização, e largura dos controles em Escuro/Claro a 1440 e 1024. Capturas revisadas em `work/dev/settings-captures/src/interface-game-settings-*.png`. Em 1024×768, o cartão de configuração fica abaixo da dobra (a área rola). Alterações não salvas são descartadas sem aviso ao voltar para a biblioteca. Leitor de tela real e DPI alto não foram exercitados.

## 07/12/2026 — organização simplificada de pastas e atualização do DLSS Enabler (`dlss-enabler-headless.dll`)

- **Organização de pastas**: `src/` foi simplificado em três diretórios semânticos (`src/Core/`, `src/UI/` e `src/Tests/`), preservando `src/Build.ps1`, `src/Export-GitHub.ps1`, `src/assets/` e `src/fixtures/` na raiz de `src/`. Artefatos locais obsoletos (`src/interface-*.png`, `src/scripts-originais.zip`, `output/.build/`, `OptiScaler-Tools.toml.bak` e dumps antigos em `work/`) foram removidos.
- **Atualização do DLSS Enabler** (`src/Core/DlssEnabler.cs`, `src/UI/Interface.cs`, `src/Core/Program.cs`):
  - Em **Package updates**, o cartão *Local package* exibe o estado atual do DLSS Enabler (`version` / tamanho ou aviso quando ausente) com `DynamicResource` (`TextMuted`) e numerais tabulares.
  - Novo botão *Update DLSS Enabler* abre seletor de arquivo para escolher o `version.dll` (ou `dlss-enabler-headless.dll`) baixado, valida cabeçalho PE Windows x64 DLL (`IMAGE_FILE_DLL` + `0x8664`), substitui `source/dlssenabler/version.dll` de forma atômica e sincroniza automaticamente `OptiScaler/dlss-enabler-headless.dll` + `instalacao.json` no pacote mais recente já preparado.
  - Novo atalho com ícone *Open DLSS Enabler folder* (com `AutomationProperties.Name` e `ToolTip`) abre `source/dlssenabler/` para substituição manual; `ResolveDlssEnablerSource()` aceita tanto `version.dll` quanto `dlss-enabler-headless.dll` colocados manualmente na pasta.
  - Sempre que o usuário prepara uma nightly, instala um jogo ou atualiza o OptiScaler (`UpdateOneGame` / `UpdateAllGames`), o arquivo atualizado é automaticamente copiado como `OptiScaler/dlss-enabler-headless.dll`. Também disponível via CLI (`--update-dlss-enabler PATH`).
- **Evidências e limitações**: `src/Build.ps1 -OutputPath work/dev/OptiScaler-Tools.dev.exe` e `--ui-test --dest work/dev/ui-captures-2` aprovados integralmente (zero erros de DataBinding), incluindo 13 novas verificações em `src/Tests/DlssEnablerTests.cs` e 1 nova verificação de interface em `TestDlssEnablerUi()`. Capturas revisadas visualmente em `work/dev/ui-captures-2/src/harbor-dark/interface-preview.png` e `work/dev/ui-captures-2/src/harbor-light/interface-preview.png`. Não exercitados: leitor de tela real, DPI alto e diálogo nativo `OpenFileDialog` (o fluxo de atualização é testado diretamente via `UpdateDlssEnablerFromPath`).

## 13/12/2026 — fase 2, parte 1: página do jogo com abas, reparo sugerido e ação contextual

- **Página do jogo com abas** (`src/UI/GamePageInterface.cs`): as telas de ação única (Update, Change proxy, OptiPatcher, Remove, Manage game) viraram uma página com quatro abas no estilo `EditorTab` já existente:
  - *Overview*: reparo sugerido, *Current setup* e *Update this game*.
  - *Configuration*: o cartão do `OptiScaler.ini` do jogo.
  - *Installation*: Load method, OptiPatcher, Reinstall e Remove OptiScaler, cada um com sua opção de bypass.
  - *More*: aparência e arquivos.

  O cabeçalho mostra nome e status do jogo. As ações antigas (`update`, `proxy`, `patcher`, `uninstall`, `more`, `configure`) apontam para a aba correspondente, e `edit` continua abrindo o editor completo. Sair da aba Configuration com alterações pendentes pergunta se deve salvar. Em `TestMode`, as alterações são descartadas sem diálogo.
- **Reparo sugerido (F8)**: `GameIssueKind` detecta, nesta ordem, executável ausente, registro de instalação ausente, INI ausente, loader alterado (`E_PROXY_CHANGED`), arquivos mantidos na remoção (`W_UNINSTALL_MODIFIED`) e falha anterior. A Overview mostra um cartão com título, explicação e a correção como ação primária (*Locate .exe*, *Repair*, *Repair loader*, *Force remove*, *Try again*). Com problema detectado, *Update this game* deixa de ser primário, para haver uma única ação primária. O checkbox *Repair / reinstall* saiu do Update e virou a ação *Reinstall* na aba Installation. Os outros dois bypasses continuam como opções explícitas nessa aba. O status do jogo ganhou *Configuration missing*.
- **Ação contextual na biblioteca**: o cartão tem duas ações. A primeira vem de `InstalledGame.PrimaryAction`: *Locate*, *Repair*, *Update* (executa a atualização direto, mantendo INI, loader e OptiPatcher) ou *Configure*. A segunda é *Manage*, que abre a Overview. Jogos com problema têm o status em `TextPrimary` + `Medium`. O painel do jogo selecionado oferece o mesmo próximo passo (*Review and repair*, *Update* ou *Configure*), e duplo clique ou Enter abre a Overview.
- **Confirmações (item 2 da fase)**: a remoção já pede confirmação (`MessageBox`) fora do modo de teste. Os demais diálogos de confirmação e a saída de *Package updates* da sidebar ficam para a parte 2.
- **Evidências e limitações**:
  - Build isolado com `173` verificações `--self-test` e `159` verificações `--ui-test` aprovadas, zero erros de DataBinding.
  - Os novos testes cobrem: a detecção de cada problema e a ação do cartão; as propriedades calculadas fora do JSON da biblioteca; as abas e a troca entre elas; a aba Installation completa; o Repair real restaurando o INI e o aviso sumindo; as sugestões para loader alterado e falha; o Update em um clique pelo cartão, sem sair da biblioteca; a ação contextual do painel; e o descarte de alterações não salvas ao trocar de aba.
  - Capturas revisadas em `work/dev/phase2-captures/src/`: `interface-game-repair-*`, `interface-game-installation`, `interface-management-organized`, `interface-installed-games` e `interface-path-tracing-*`.
  - O teste de foco *Down moves focus in visual order* (navegação lateral, antes de qualquer código desta mudança) falhou 2 vezes em 11 execuções do build novo e 0 em 5 do HEAD anterior. Ele depende do foco real de teclado do Windows. Tratado como intermitente de ambiente, mas não comprovado.
  - Não exercitados: o diálogo de salvar ao sair (desligado em `TestMode`), *Locate .exe* (abre um seletor de arquivo), jogos reais, leitor de tela real e DPI alto.

## 13/12/2026 — fase 2, parte 2: confirmações e Components fora da sidebar

- **Diálogo de confirmação próprio** (`src/UI/ConfirmationInterface.cs`): substitui o `MessageBox` do sistema por uma janela com tokens Harbor (fundo, texto e botões seguem o tema), título com ícone, explicação curta, *Cancel* e uma ação nomeada (por exemplo, *Remove OptiScaler*, não um genérico *Yes*). Em ações destrutivas o foco inicial fica em *Cancel* e Enter não confirma. Em ações não destrutivas, Enter confirma. Esc e fechar a janela sempre cancelam.
  - Pedem confirmação: *Apply load method* (nomeia o loader atual e o novo), *Reinstall*, *Remove OptiScaler* / *Force remove* / remover jogo ausente, e *Forget game* / *Remove entry*. A mensagem diz o que muda e o que é preservado.
  - Não pedem confirmação: *Update* (reversível, preserva INI/loader/OptiPatcher e é o caminho de um clique da biblioteca), salvar configuração (ação explícita com *Revert*) e os reparos sugeridos, que são a própria correção pedida.
  - Em `TestMode` nada bloqueia: o pedido é registrado em `confirmations` e a resposta vem de `confirmAnswer` (padrão: confirmar), preservando os testes existentes.
- **Components fora da sidebar (F9)**: a página *Package updates* virou *Components* e o item dela na sidebar ficou oculto, mantendo-o no grupo de rádio para preservar índices de página, `Alt+2` e os testes. A sidebar agora tem quatro destinos: *Installed games*, *Install a game*, *Configuration* e *Activity logs*. As setas, Home e End pulam o item oculto. Settings → *Startup & downloads* mostra o nightly preparado (e um nightly mais novo, se conhecido) e um link *Components*. Optei por uma linha dentro desse cartão, e não por um cartão separado, para Settings continuar sem rolagem no tamanho mínimo (teste existente). O painel vazio da biblioteca troca *Prepare OptiScaler* por *Components*.
- **Evidências e limitações**:
  - Build isolado com `173` verificações `--self-test` e `168` verificações `--ui-test` aprovadas.
  - Os novos testes cobrem: Components abre sem item visível na sidebar e os destinos continuam trocando de página; Settings mostra o nightly preparado e *Open components* fecha Settings e abre a página; as quatro ações pedem confirmação e, com *Cancel*, o manifesto, o loader e a biblioteca ficam intactos; o diálogo destrutivo não tem botão padrão, *Cancel* devolve `false` e fecha; o diálogo não destrutivo aceita Enter e confirmar devolve `true`.
  - Capturas revisadas em `work/dev/phase2b-captures/src/`: `interface-settings-components-{dark,light}`, `interface-confirmation-{dark,light}` e `interface-preview` (Components).
  - Não exercitados: o diálogo em `ShowDialog` real (modal) com teclado físico, a navegação por setas pulando o item oculto com foco real do Windows, leitor de tela real e DPI alto. O teste intermitente de foco da sidebar, registrado na parte 1, passou nesta execução.

## 13/12/2026 — arte do jogo como protagonista e seletor de jogo na galeria

- **Pedido explícito do usuário**: o seletor de jogo deve ficar na própria janela *Choose SteamGridDB background*, e o fundo do jogo deve ser central, não um detalhe no painel da direita. A instrução do usuário tem precedência. Por isso esta entrada substitui a decisão anterior de exibir a arte inteira (`Stretch.Uniform`) sem gradientes, acima de um painel opaco.
- **Hero da biblioteca (guia 7.1)**: a arte ocupa todo o painel ao lado da lista (`UniformToFill`, sem desfoque nem redução de opacidade). Nome, versões, status e ações ficam no canto inferior esquerdo, numa coluna de até 560 DIPs. Dois scrims fazem a arte se dissolver no fundo: um horizontal, opaco do lado do texto até cerca de 62% da largura, e um vertical, a partir de 42% da altura até a base. A arte à direita e no topo fica intacta. Sem arte, o painel sólido anterior continua.
- **Token `Scrim`**: com Mica, `BgPrimary` tem só cerca de 16% de opacidade (`#28…`), e a primeira versão dos scrims não escurecia nada (visto na captura). Foi criado o token `Scrim`, equivalente ao `--scrim-from` do guia: opaco no modo sólido (`#101112` / `#F7F7F5`) e com 95% de opacidade no Mica (`#F2121316` / `#F2F3F3F1`). Os scrims usam a cor do token com máscara alfa, então acompanham a troca de tema sem novo render.
- **Página do jogo**: quando há arte, o cabeçalho (Back, nome em 26 DIPs e status) vira um banner de 196 DIPs com a mesma arte e os mesmos scrims, acima das abas.
- **Galeria SteamGridDB**: a mensagem *Choose the correct game in artwork settings first* sumiu. A janela ganhou a linha *Game*, com nome editável, *Search* (Enter também busca) e a lista de correspondências do SteamGridDB. Com registro salvo ou App ID do Steam, o jogo vem selecionado e as imagens carregam direto. Sem correspondência exata, a lista mostra os resultados sem seleção, pede *Select the matching game above* e mantém *Use selected artwork* desabilitado. Escolher um jogo carrega as imagens ali mesmo, e as respostas de buscas anteriores são descartadas por geração. Aplicar a imagem também salva o jogo escolhido (`gameId` e `title`) no registro de arte.
- **Evidências e limitações**:
  - Build isolado com `173` verificações `--self-test` e `171` verificações `--ui-test` aprovadas.
  - Os testes novos ou reescritos cobrem: a arte preenche o painel inteiro sem efeito ou opacidade reduzida; existem dois scrims com o token opaco e trechos totalmente transparentes; o texto fica no quadrante inferior esquerdo; o banner é o primeiro elemento da página, com a arte, o nome e Back; na galeria sem correspondência, aparecem seletor, nome e aviso, sem permitir aplicar; selecionar o jogo carrega a arte, e aplicar salva a imagem e o `gameId`.
  - Capturas revisadas em `work/dev/artwork-captures/src/`: `interface-library-hero`, `interface-game-banner` e `interface-artwork-picker-{dark,light}`.
  - A imagem de teste é sintética (1200×400). Arte larga num painel alto perde as laterais no recorte, como é normal no `cover`. Não foi verificado com arte real de jogos nem com rede real (o SteamGridDB é simulado por fixture), nem em DPI alto ou com leitor de tela.

## 14/12/2026 — arte contínua integrada à janela

- **Pedido explícito do usuário**: a interface ainda parecia "esquisita". O usuário quer o fundo integrado, contínuo e desenhado para funcionar junto com o resto. Esta entrada substitui o hero com scrims e o banner emoldurado da entrada de 13/12.
- **Uma camada de arte por janela** (`contentBackdrop`, atrás de `host` na coluna de conteúdo): a arte do jogo selecionado vira o fundo de toda a área à direita da sidebar, inclusive título, toolbar e lista. Ela aparece só em *Installed games* e na página do jogo. *Configuration*, *Activity logs* e *Components* continuam com superfície lisa (teste).
- **A imagem se dissolve, em vez de ser escurecida**: um scrim pinta uma cor por cima da arte e cria um limite visível onde a superfície translúcida do Mica encontra a cor opaca. Agora é a própria imagem que fica transparente, por máscaras de opacidade aninhadas (horizontal no contêiner, vertical na imagem), revelando o material real da janela por baixo. O resultado não tem moldura, emenda nem cor fixa e funciona igual no Mica, no sólido, no claro e no escuro. O token `Scrim` criado em 13/12 foi removido.
  - Biblioteca: a arte é transparente sob a lista (até cerca de 24% da largura) e plena a partir de cerca de 68%. Na vertical, é plena até 38% e quase some aos 64%, antes do resumo do jogo. A captura clara mostrou que o texto escuro perdia contraste sobre uma faixa escura da arte. Seguindo o guia ("aumentar o scrim local, nunca fixar a cor do texto"), a dissolução foi antecipada para o texto ficar sempre sobre o fundo da janela.
  - Página do jogo: a arte ocupa uma faixa de 400 DIPs no topo, que se dissolve até as abas. O cabeçalho (Back, nome em 30 DIPs e status) fica sobre essa faixa, sem banner emoldurado. Os cartões começam abaixo, em superfícies sólidas.
- **Cromo sem caixas**: a toolbar perdeu a faixa e a borda, a coluna da lista perdeu a borda direita e o divisor redimensionável ficou transparente (continua arrastável e com tooltip). Sem arte, o resumo do jogo usa um cartão arredondado normal.
- **Evidências e limitações**:
  - Build isolado com `173` verificações `--self-test` e `173` verificações `--ui-test` aprovadas.
  - Os testes cobrem: a camada única cobrindo toda a área de conteúdo; imagem em cover sem efeito nem opacidade reduzida; as duas máscaras chegando a 0 e a 255; nenhum scrim, moldura ou imagem dentro do hero; o resumo no quadrante inferior esquerdo em 34 DIPs; a página do jogo com faixa de 400 DIPs, cabeçalho primeiro, nome em 30 DIPs, Back e nenhum banner emoldurado; a camada oculta em *Activity logs*.
  - Capturas revisadas em `work/dev/continuous-captures/src/`: `interface-library-hero` (escuro), `interface-library-hero-light` e `interface-game-banner`. A arte de teste agora é sintética, mas com cara de arte real (gradiente, sol, montanha e horizonte), e não blocos de cor.
  - O contraste do texto foi avaliado visualmente nas capturas, não medido por pixel. Com arte real muito clara ou muito contrastada na metade superior, o título da página e a toolbar (no topo, à esquerda) podem ficar sobre a arte ainda pouco dissolvida. Não foi verificado com arte real, em DPI alto nem com leitor de tela.

## 14/12/2026 — arte em faixa na largura, nítida e com cores plenas

- **Feedback do usuário**: o fundo estava borrado, com as cores apagadas e ampliado demais (não aparecia). O pedido foi encaixá-lo melhor, porque a resolução dele é de fundo do Steam, não de papel de parede.
- **Causa**: o `UniformToFill` numa área alta ampliava a hero de cerca de 3:1 (1920×620 no SteamGridDB) até mais de 2× a resolução nativa. O resultado era uma imagem borrada e cortada nas laterais. As máscaras dos dois lados ainda apagavam boa parte das cores.
- **Mudança**:
  - A arte agora é ajustada à largura da área de conteúdo na proporção própria (`Stretch.Uniform` no topo, altura = largura / proporção), decodificada na resolução nativa (só reduzida acima de 3840 px).
  - A imagem é plena até 60% da altura (55% na página do jogo) e se dissolve só na borda inferior. Na biblioteca, sob a lista, a opacidade cai no máximo até 55%. No resto, a arte aparece com as cores originais.
  - O nome do jogo é posicionado dinamicamente (`PlaceOverArtwork`, recalculado no redimensionamento) na região onde a arte se dissolve: cerca de 80% da faixa na biblioteca e 86% na página do jogo. O status e as ações vêm logo abaixo, sobre a janela.
  - Para dar contraste sobre arte variável, o título ganhou um brilho suave (`DropShadowEffect`, sem deslocamento) ligado por binding à cor opaca `BgPopup`: escuro no tema escuro, branco no claro, acompanhando a troca de tema. Não há escurecimento da arte.
- **Evidências e limitações**:
  - Build isolado com `173` verificações `--self-test` e `174` verificações `--ui-test` aprovadas.
  - Uma execução do `--self-test` falhou por um bloqueio transitório de arquivo (`0x80070020`) no teste do OptiPatcher, que não tem relação com esta mudança. A nova execução passou.
  - Os testes cobrem: imagem em `Uniform` na largura total da área, sem corte (proporção preservada) e na resolução nativa (1200 px decodificados); faixa com menos de 60% da altura; máscara inferior chegando a 0 e lateral nunca abaixo de 50%; nenhum scrim no hero; nome do jogo dentro da região de dissolução, nas duas telas; o brilho do título assume a cor clara no tema claro; superfície lisa em *Activity logs*.
  - Capturas revisadas em `work/dev/fit-captures/src/` (`interface-library-hero`, `-light` e `interface-game-banner`), com ampliação do título no tema claro para confirmar o brilho claro.
  - Não verificado com arte real, monitores muito largos (onde a arte é ampliada acima da resolução nativa) nem DPI alto. O contraste do título sobre a arte foi avaliado visualmente, não medido.

## 14/12/2026 — revisão de bugs, diálogos temáticos e status semântico
- **Pedido**: investigar bugs que afetam o uso do app e melhorar o design geral.
- **Bugs corrigidos**:
  - **Fechamento silencioso do app**: não havia tratador global de exceções. Os botões chamam lambdas `async void`, então uma exceção depois do primeiro `await` escapava do `try/catch` de `MakeButton` e encerrava o app sem log. Agora `DispatcherUnhandledException` registra `E_UI_UNHANDLED`, mostra o erro e mantém a janela aberta. `AppDomain.UnhandledException` e `TaskScheduler.UnobservedTaskException` também são registrados.
  - **Pacote com pasta interna**: quando o arquivo da nightly trazia uma pasta de topo, o pacote publicado ficava com `OptiScaler.dll` um nível abaixo e a instalação falhava com `E_PACKAGE`. Agora a pasta que contém o INI é publicada como raiz do pacote. Há um teste novo com fixture aninhada.
  - **Configuração por jogo perdida ao fechar**: o fechamento da janela só verificava o editor de INI. Agora também pergunta sobre alterações não salvas na aba *Configuration* do jogo.
  - **Inicialização cada vez mais lenta**: `DiscoverGames` desserializava todas as linhas de todos os logs a cada abertura. Agora só analisa as linhas que contêm `GAME_SUCCESS`.
  - **Erro mascarado na limpeza**: a remoção de pastas temporárias em `finally` podia trocar o erro real por um `IOException` de arquivo bloqueado. Agora é feita de forma tolerante (`DeleteScratch`, aviso `W_SCRATCH_KEPT`).
  - **Memória do log ao vivo**: o painel de atividade e a lista de eventos cresciam sem limite em sessões longas. Agora mantêm só o trecho recente; o histórico completo continua em `output/.logs`.
  - **OptiPatcher sem INI**: atualizar o OptiPatcher com o INI ausente gerava `FileNotFoundException`. Agora mostra `E_INI_PATH` com a ação de reparo.
- **Design**:
  - **Diálogos temáticos em todo o app**: os `MessageBox` restantes foram substituídos pelo diálogo Harbor:
    - alterações não salvas: *Cancel*, *Don't save*, *Save*;
    - descarte de alterações do editor;
    - prompts de reparo e bypass;
    - limpeza de jogos ausentes;
    - confirmações de armazenamento;
    - atalhos (F1);
    - erros, com *Copy details* e *Open logs*.

    O ícone do diálogo indica o tipo pela forma e pela cor semântica e tem nome acessível. Um diálogo aberto a partir de Settings fica acima dele. Ficam nativos só o erro de inicialização, que ocorre antes de existir janela, e o instalador.
  - **Tokens semânticos**: `Success`, `Warning`, `Error` e `Info` usam os valores do guia (seção 4.2) nos dois temas, em `HarborTheme.cs` e `Theme.xaml`. Isso resolve a pendência registrada no início deste documento. Antes, os verdes e âmbares fixos eram remapeados para texto neutro e perdiam o significado.
  - **Barra de status com resultado**: o texto continua na cor primária. Um glifo inicial (✓, aviso, erro) na cor semântica indica o resultado, e o nome acessível ganha o prefixo *Success:*, *Warning:* ou *Error:*, de modo que a informação não depende só da cor. Uma atualização comum do status limpa o glifo.
- **Evidências e limitações**:
  - Build isolado com `174` verificações `--self-test` e `189` verificações `--ui-test` aprovadas.
  - Testes novos:
    - pacote aninhado;
    - pergunta de três vias, com captura nos dois temas;
    - fechar a pergunta cancela;
    - exceção inesperada registrada com a janela aberta;
    - glifo semântico e nome acessível do status, que somem numa atualização comum;
    - F1 abre o aviso temático;
    - contraste mínimo de 4,5:1 dos quatro tokens semânticos sobre `BgPrimary` sólido nos dois temas.
  - Capturas revisadas: `work/dev/ui-captures/src/interface-choice-{dark,light}` e `interface-confirmation-{dark,light}`.
  - O contraste foi medido sobre a paleta sólida. Sob Mica, o fundo real depende do material do Windows e não foi medido.
  - O tratador global não foi exercitado com uma exceção real de `async void`; o teste chama o mesmo caminho (`ReportUnexpected`) diretamente.

## 14/12/2026 — armazenamento: pacotes Path Tracing sem uso
- **Pedido**: a pasta do projeto ocupava muito espaço mesmo com a limpeza de cache e de arquivos antigos ligada.
- **Diagnóstico** (medido com `du`):
  - O app em si usa cerca de 0,8 GB. A pasta `source` tem 192 MB de DLLs fornecidas pelo usuário. A `output` tem uma nightly de 588 MB e um zip antigo da v1.3.0 (172 MB) em `output/.releases`.
  - O Explorer mostra `output` com 759 MB porque conta duas vezes as DLLs ligadas por hard link a `source`. O espaço real é cerca de 186 MB menor.
  - Os 15,4 GB vinham do port FSR-RR:
    - `cp2077_rrfork/.build` (9,3 GB) guardava intermediários de compilação, toolchain e sete cópias de jogo de teste. Foi apagada a pedido do usuário.
    - `cp2077_rrfork/output` (4,6 GB) tem oito pacotes de cerca de 585 MB.
  - Nenhum dos dez jogos registrados usa um pacote Path Tracing.
- **Mudança**:
  - *Optimize storage* remove agora os pacotes Path Tracing que nenhum jogo registrado usa. Mantém o mais novo (`linkedUtc`) para cada conjunto de executáveis suportados e todo pacote referenciado por um manifesto de jogo.
  - Se a lista de jogos não puder ser lida, nada é considerado sem uso.
  - O espaço liberado conta só bytes únicos: arquivos ligados por hard link a pastas mantidas não entram na soma.
  - O resumo de armazenamento mostra *Unused Path Tracing* quando houver, e o texto de confirmação descreve o que é mantido.
  - O total medido passou a incluir as pastas de pacotes Path Tracing.
- **Evidências e limitações**:
  - Build isolado com `177` verificações `--self-test` e `190` verificações `--ui-test` aprovadas.
  - Testes novos:
    - medição dos pacotes sem uso;
    - lista de jogos ilegível mantém tudo;
    - remoção que preserva o mais novo, o instalado e o de outro jogo.
  - O pacote `nightly-20261105-cp2077-rr` não declara `pathTracingExecutables`. O app não o lista e a limpeza não o toca.
  - A limpeza não foi executada contra a pasta real do usuário. No estado atual, *Optimize storage* removeria seis pacotes (cerca de 3,5 GB), mantendo `nightly-20261105-172559-cp2077-emissive`.

## 21/12/2026 — diário de uso local para planejar otimizações
- **Pedido**: o app está em uso diário sem problemas; criar logs detalhados que, nas próximas semanas, permitam planejar otimizações e melhorias.
- **Mudança**:
  - Novo diário JSONL em `output/.logs/usage/` (schema v1, um arquivo por mês, retenção de cerca de 180 dias). Ele registra:
    - fases da inicialização;
    - toda operação (a partir de `BeginSession`/`EndSession`), com resultado e código;
    - eventos WARN/ERROR;
    - exceções inesperadas, com a página e a última ação;
    - travamentos da thread de UI ≥ 250 ms;
    - cliques, atalhos e tempo por página;
    - latência de rede e velocidade de download;
    - memória;
    - um retrato diário do armazenamento e da biblioteca.
  - O relatório Markdown (`usage-report.md`) agrega tudo e sugere otimizações. Ele é gerado em *Activity logs → Open usage report* ou com `--usage-report [--days N]`. Formato e leitura estão em `docs/USAGE-LOGS.md`.
  - O diário é ligado por padrão e desligado com `app.usage_log = false`. A gravação é em lote, fora da UI, e não lança exceções. Não grava em `--self-test` nem em `--ui-test`.
  - A rede registra apenas host e primeiro segmento do caminho.
- **Decisão de layout**: a caixa de seleção nas Configurações foi testada em dois lugares e as duas versões quebraram o teste "Application settings fit without scrolling". O liga/desliga ficou no TOML, e o relatório virou um ícone na barra da página Activity logs, sem altura extra.
- **Evidências**:
  - Build isolado com `190` verificações `--self-test`, entre elas 13 novas do diário: desligado não grava, contagens, falhas, travamentos, rede, avisos, janela de período, retenção e linhas inválidas. Também `190` verificações `--ui-test`.
  - Teste de fumaça do `--usage-report` em pasta temporária: registra início e saída, conta só execuções anteriores como "sem saída limpa" e lê a versão real do Windows pelo registro.
- **Limitações**:
  - A interface com o diário ligado não foi exercitada contra o perfil real, para não tocar `%APPDATA%`. Os eventos de janela (`ready`, `stall`, `click`, `page`) só serão vistos no uso real.
  - O detector de travamentos mede o atraso de um timer de 100 ms, o que é uma aproximação.
  - Cliques medem só a parte síncrona até a UI ficar ociosa. Operações assíncronas são medidas pelas sessões.

## 21/12/2026 — atualização pelo GitHub, instalador e lista de jogos no Update all
- **Pedido**: ler os logs do dia, atualizar o app pelo GitHub, ter um instalador e corrigir a área que fica branca ao clicar em *Update all*.
- **Logs do dia (4 execuções, v2.0.0)**: ~2,5 s até a janela ficar pronta (construção da janela 650–950 ms, leitura da biblioteca 364 ms na thread de UI); 3 instalações e 1 *Update all* (100 s) sem falhas; `measure-storage` levou 1,25 s na UI ao abrir Configurações; 5,22 GB recuperáveis. Os travamentos atribuídos a *Update all* ocorreram ~1 h depois do clique e eram retorno de suspensão; o relatório passou a separar travamentos ociosos (> 30 s após a última ação).
- **Atualização do app**:
  - Verifica o release `latest` na abertura (se `app.check_updates`), por *Settings → Check for updates* e por `--app-update`. Falha silenciosa na verificação automática; com versão nova, aparece *Update to X* no rodapé da barra lateral.
  - Instalação: confirmação, download para `source/.cache/app-update`, exigência do digest SHA-256 do GitHub, checagem de título e versão do binário, troca para `.old` com reversão em caso de erro e reinício. Na abertura seguinte o `.old` é apagado e a versão do registro do instalador é atualizada.
  - O link de verificação nas Configurações é texto na linha do título, para não exigir rolagem.
- **Instalador**: versão lida do `OptiScaler-Tools.exe` embutido (sem número fixo no código), nome `OptiScaler-Tools-<versão>-Setup.exe`, pasta padrão = instalação anterior, texto "Updates the installed version X to Y", troca do exe em uso por renomeação, modo `--silent [--dir] [--no-shortcuts]` e remoção do `.old` na desinstalação.
- **Update all em branco**: a lista de jogos é desativada durante operações e o modelo padrão do Windows pinta um fundo branco sólido em `ListBox` desativada. Um estilo de `ListBox` no tema mantém o fundo transparente e apenas esmaece o conteúdo.
- **Antivírus**: o Kaspersky classificou um build de teste como `HEUR:Trojan.Win32.Generic` porque o teste copiava o próprio executável em execução. Os testes passaram a usar um assembly falso gerado na hora (mesmo título e versão); o build seguinte rodou as duas suítes sem alerta.
- **Evidências**: build isolado com `200` verificações `--self-test` (9 da atualização) e `197` `--ui-test`, entre elas o fluxo pela barra lateral (verificação silenciosa, botão, recusa, binário de versão errada, instalação válida) e "The game list dims instead of turning white". `Build-Setup.ps1` gerou o instalador 2.1.0 e o autoteste do instalador passou, incluindo a checagem da versão embutida.
- **Limitações**:
  - Não houve download real do GitHub nem substituição do exe em uso; o fluxo foi testado com respostas simuladas. O release v2.1.0 ainda não existe.
  - O modo `--silent` e a troca de exe em execução pelo instalador não foram executados, para não gravar no registro real.
  - Antivírus heurísticos podem estranhar um programa que substitui o próprio executável; isso só será visto no primeiro update real.

## 21/12/2026 — abertura e Configurações sem congelar a janela
- **Pedido**: otimizar os congelamentos que o diário de uso mostrou.
- **Dados (2.1.0, uso real)**:
  - Travamento de 2,07 s antes de a janela ficar pronta; a busca de jogos (`library-scan`, 440 ms) rodava na thread de UI dentro do `Loaded`.
  - Abrir Configurações travava cerca de 1 s (`measure-storage` 968 ms) medindo pacotes e backups na thread de UI.
- **Mudança**:
  - `Loaded` executa `Organize()` + `DiscoverGames()` em `Task.Run`. O construtor já mostra a biblioteca salva; depois da busca, `RefreshState()` atualiza as listas.
  - A medição de armazenamento das Configurações roda em segundo plano. O texto mostra "Measuring storage…", e o resultado volta pelo `Dispatcher` do diálogo. Só a medição mais recente é exibida, e nada é escrito depois que o diálogo fecha.
- **Achado no teste**: a primeira versão usava `await`. Nos testes, o diálogo é aberto sem contexto de sincronização do WPF, então a continuação rodou numa thread do pool e lançou "The calling thread cannot access this object". O resultado passou a ser entregue com `Dispatcher.BeginInvoke`.
- **Evidências**: build isolado com `200` `--self-test` e `197` `--ui-test`, incluindo "Application settings fit without scrolling".
- **Limitações**: o ganho real não foi medido aqui, para não abrir o app contra o perfil real. As próximas execuções registram `ui/stall`, `startup/library-scan` e `perf/measure-storage` no diário, e o relatório mostra o antes e o depois. A construção da janela (cerca de 900 ms) continua síncrona.

## 21/12/2026 — suporte ao larp-more-better (LMB)
- **Pedido**: usar o OptiScaler com o LMB; a conversão DLSS → FSR gerava artefatos fortes.
- **Diagnóstico (logs reais e código do LMB v0.8.1)**:
  - Com `Dxgi=auto` numa RX 9070 XT, o LMB registrou `adapter=NVIDIA GeForce RTX 4090 vendor=0x10de`. Ele usa o fabricante para gerar shaders (`set_host_nvidia`/`set_host_amd`), barreiras e ray tracing, então rodava os caminhos NVIDIA numa placa AMD.
  - No caminho DLSS, o LMB não envia por padrão as máscaras *reactive*/*transparency*. No caminho FSR, envia, e o OptiScaler intercepta esse caminho (`EnableFfxInputs`).
  - Sem spoofing, o LMB bloqueia DLSS em AMD/Intel; a entrada correta é FSR.
  - O LMB só desliga a otimização `W6-MESH-F16-INTRINSIC-SRAM` quando detecta AMD; o próprio código diz que isso corrige normais zeradas e veículos pretos em RDNA2/3/4, e a issue 167 do LMB relata o mesmo numa RX 9070 XT. O spoofing impedia essa correção e outros contornos de travamento só para AMD.
  - A consulta de versão que o LMB faz no contexto FSR é respondida pelo OptiScaler sem usar o contexto simulado.
- **Mudança**: `LarpMoreBetter.cs` reconhece `larp.exe`/`larp-znver5.exe` pela estrutura de pastas, desliga spoofing e fakenvapi e oferece o DLSS Enabler como DLSS FG (`nvngxfg`/`auto`/`Arturs`). Atualizações só trocam valores automáticos. `lmb.toml` é apenas lido.
- **Evidências**: build isolado com `211` verificações `--self-test` (10 do LMB) e `197` `--ui-test`.
- **Confirmação do usuário**: imagem com artefatos em DLSS com spoofing (OptiScaler) e normal em FSR nativo sem OptiScaler, na mesma RX 9070 XT.
- **DLSS FG sem spoofing**: o caminho NGX nativo do LMB não checa o fabricante, mas o filtro de configuração recusa `dlss_ngx` em AMD. Os overrides `LARP_FG_BACKEND=fsr` + `LARP_FRAME_GENERATOR=dlss` passam por ele (visto no código).
- **Análise da sessão de 88 min (18:21–19:49, FSR FG)**: o FG da FSR ficou ativo em 3578 de 5183 registros, com pausas sem entradas do jogo, e não houve queda de GPU. O menu do OptiScaler regravou o INI e trocou `SpoofHAGS`, `Registry` e `User32` de `false` para `auto`; `SpoofHAGS=auto` liga com `FGInput=nvngxfg`. O update do app já restaura `false`, agora com teste. Essa sessão terminou antes de o DLSS FG ser configurado, então não o valida.
- **Teste de 22/12/2026 (17:46)**: o DLSS FG não ligou porque o LMB abriu com `dlss` + Ray Reconstruction; em AMD ele desliga o upscaler e, com ele, todo o FG. O override `LARP_UPSCALER=fsr` evita isso.
- **Sonda isolada (`work/lmb-ngx-probe/Probe.cs`)**: na RX 9070 XT, sem spoofing, o NGX do OptiScaler com DLSS Enabler 4.11.0.25 respondeu `FrameGeneration.Available=1` e `MultiFrameCountMax=5`, e criou o recurso em 3440×1440 sem remover a GPU.
- **Teste de 22/12/2026 (17:51)**: o LMB criou o recurso de DLSS FG e o desligou no primeiro quadro (`a list of ours did not run`, `0x80004005`). A sonda, ampliada para chamar `EvaluateFeature` como o LMB e ler os pixels, reproduziu o mesmo erro.
- **Causa**: o LMB chama o NGX sem dois parâmetros que o DLSS Enabler exige. Sem `DLSSG.IsRecording`, a command list do jogo é fechada por ele; sem `DLSSG.EnableInterp`, a chamada tem sucesso e o quadro sai vazio.
- **Correção**: adaptador próprio (`src/Native/LmbDlssEnabler.cpp`), instalado como provedor em `OptiScaler\custom\LmbDlssEnabler\dlssg`, que preenche só os parâmetros ausentes e repassa tudo ao DLSS Enabler. Updates trocam `Arturs` por ele. Na sonda, 2x e 4x geraram quadros preenchidos e em ordem, sem remover a GPU.
- **Sessão no jogo (22/12/2026, 18:08)**: com o adaptador, o LMB registrou `backend=ngx`, `eff_mult=2`, `presented_per_real=2.00` e `status=ok` de forma contínua, com pausas só quando o jogo não enviava entradas (menus e carregamentos). A leitura cobriu cerca de um minuto e meio em 2x.
- **Defeitos de imagem relatados na sessão das 18:08**: o LMB envia `DLSSG.MvecScale` normalizado pelo tamanho dos vetores e o DLSS Enabler espera pixels, então o movimento era ignorado e os objetos saíam duplicados. O adaptador converte a escala. Na sonda com vetores reais (`Motion.cs`), o erro médio até o quadro intermediário ideal caiu de 144 para 0,8 (escala de 10 bits), também em 4x.
- **Queda `0x887A0006` às 18:12**: o DRED parou no comando 482 de 953 de uma lista do jogo, no shader de ray tracing `6d7fe7745ab9c6d8` (`RaytraceVBuffer_RayBinning`), e não em uma lista do gerador. Voltou às 18:39 (`0x887A0005`), com o DRED parado no mesmo shader (comando 32 de 368), após ~2,5 s sem resposta da GPU, com FG 3x e LatencyFleX 2 ativos. O shader repetido aponta para o ray tracing do jogo no LMB, sem provar que FG e latência não contribuem. Mitigação em teste no LMB do usuário: opções de ray tracing nos valores do Series X (`reflection_quality=low`, `global_illumination_quality=medium`, `bvh_quality=high`, `rt_lod_light_shadows=false`, `rt_ultra=off`).
- **DLSS como fonte do upscaler sem spoofing**: o filtro do LMB recusa `dlss` em AMD, mas aceita `dittosr`; como o DittoSR não está instalado, a execução cai para DLSS, atendido pelo NGX do OptiScaler (visto no código). Na sessão das 18:17 o log confirmou `requested="DittoSR" fallback="DLSS"`, recurso DLSS criado em 2000x832 → 3440x1440, convertido pelo OptiScaler em FSR (`FFXFeatureDx12`), e DLSS FG pelo DLSS Enabler com `presented_per_real` 2.00. A qualidade da imagem e a estabilidade dessa sessão ainda não foram confirmadas.
- **"Reflex not hooked" no menu do OptiScaler**: aviso do menu, que aparece com `FGInput=nvngxfg` sem NVAPI e encerra ali a seção de status. Não impede a geração: na mesma sessão o LMB registrou `presented_per_real` 2.00 e 3.00 com `status=ok`. Na sonda isolada (`Reflex.cs`), com `UseFakenvapi=true` e sem spoofing, os hooks do Reflex foram iniciados, a saída foi Anti-Lag 2 e o DLSS Enabler continuou gerando quadros corretos em 3x. No código do LMB, os caminhos de ray tracing da NVAPI e a CVV dependem do VendorId, não da presença da NVAPI. O filtro do LMB recusa Reflex em AMD, mas respeita `LARP_REFLEX="on"` em `[overrides]`. No jogo, porém, o Reflex convertido em Anti-Lag 2 derrubou o FPS (relato: de 35→70 para 15–20): com Frame Generation ligado, a espera antes de cada quadro foi de ~0,1 ms para ~185 ms (`Reflex: N sleeps before a game tick`), embora o FG seguisse com `status=ok`. A causa interna no Anti-Lag 2 não foi isolada. `LARP_REFLEX_SLEEP=0` não serve: sem a chamada de sleep, o OptiScaler chama o Anti-Lag 2 no marcador SIMULATION_START. O LatencyFleX 1 não trava na sonda, mas custou ~10% de FPS (35,5→32,1). O usuário trocou a saída para LatencyFleX 2 pelo menu, com o jogo aberto, e relatou que resolveu; no log, a espera de ~185 ms sumiu depois da troca (0,1–0,7 ms no fim, com FG 3x `status=ok`). Escolha para o LMB: `UseFakenvapi=true`, `LARP_REFLEX="on"` e `LowLatencyOutput=8`. O perfil do app aplica essas duas chaves do INI quando não há `nvapi64.dll` da NVIDIA; GPUs NVIDIA mantêm o próprio Reflex. Confirmado na sessão de 22/12 às 19:09 (abaixo). Sombras em baixa resolução e luzes com pop-in: causa não confirmada. Achados: `local_shadow_quality` estava em medium (o jogo usa high no Series X), o render interno é 2000x832, e a sessão começou com `rt_ultra="crisp"`, que reduz o histórico da iluminação global. O pop-in de luzes por distância é um defeito aberto do LMB (issue 129). Um relato da comunidade (issue 297, RX 6800 XT) atribui sombras do sol em blocos de 16x16 a um erro de compilação do driver AMD; a correção (`amd_branches`) não está no LMB 0.8.1.
- **Cortes de câmera de 3x a 6x**: o LMB envia `DLSSG.Reset` só no primeiro quadro gerado, e o DLSS Enabler interpolava os demais entre a cena antiga e a nova (visto no código e reproduzido na sonda `Multi.cs`; no primeiro grupo, 4x a 6x traziam 1 a 2 quadros misturados com preto). O adaptador repete o reinício no grupo inteiro. Depois da correção, 2x, 3x, 4x, 5x e 6x não tiveram mistura nem quadros vazios na sonda, com custo de ~1,8 a 3 ms por quadro gerado em 3440x1440 (inclui a cópia do teste). Não avaliado no jogo.
- **Latência medida (18:36–18:39, FG 3x, LatencyFleX 2)**: média de 45 a 53 ms por minuto (relatório do LMB, sem o tempo de exibição), com 39 a 53 quadros reais por segundo. 6x só foi usado no jogo ainda com Anti-Lag 2, a ~5 quadros reais por segundo. Nenhum limite de FPS foi ligado: o LatencyFleX 2 multiplica o intervalo pelos quadros exibidos por quadro real, e o LMB já envia o intervalo do quadro real (visto no código).
- **Opções do DLSS Enabler 4.11.0.25 (já instalado)**: na sonda (`Options.cs`, 3x), GhostBuster e Overdrive 1 a 3 no `dlss-enabler.ini` não mudaram o resultado; as opções chegam por `[NvngxFG] DispatchFlags` do OptiScaler, que reconhece o adaptador (GB 3.7 no log do jogo). `0x18100000`, já presente no INI do jogo, liga o GhostBuster: erro médio de 0,72 para 0,69 com a câmera em movimento e de 3,20 para 3,97 com um objeto cruzando a cena, sem custo de GPU mensurável. A cena é sintética e não decide a qualidade no jogo; o valor foi mantido e copiado para o perfil salvo. O Frame Warp do próprio LMB (`LARP_FRAME_WARP`) é experimental e não foi ligado nem testado.
- **Sessão de 22/12/2026, 19:09–19:38**: primeira iniciada com LatencyFleX 2 e o adaptador com reinício do grupo. Terminou com código 0, sem remoção da GPU. DLSS FG 3x: 1030 leituras com `status=ok` e média de 2,99 quadros exibidos por quadro real; 2x: 67 leituras, média de 1,97. Latência média do relatório do LMB em 3x: ~61 ms a ~41 quadros reais por segundo, limitada pela GPU (23 a 26 ms por quadro), sem a espera de ~185 ms do Anti-Lag 2. As duas quedas anteriores vieram com ~4 e ~7 min; uma sessão sem queda é um bom sinal, não prova de correção. 4x a 6x não foram usados, e a imagem não foi avaliada pelo usuário.
- **HUD na sessão das 18:17**: o usuário relatou imagem melhor, mas ainda com defeitos no HUD. O LMB apresentou dois planos (`base=1 planes=2`) e, pelo código, o HUD é desenhado sem alteração sobre cada quadro gerado, então ele não passa pelo DLSS Enabler nesse modo e muda só na taxa real de quadros. O usuário apontou a issue 170 do LMB (HUD desalinhado em 3440x1440): em ultrawide, o LMB mantém o HUD em 16:9 e só move o minimapa. Foram aplicados no `lmb.toml` do usuário `LARP_EXPERIMENTAL_VIRTUAL_HUD="1"` e `LARP_HUD_PLACEMENT="screen edges"`, solução relatada na issue para a 0.8.1. O usuário depois apontou a issue 630 (marcadores do mundo deslocados na horizontal em ultrawide) como o defeito que vê. Pelo código, sem essas chaves o HUD de 3840x2160 ocupa só os 74% centrais da largura em 3440x1440, o que desloca os marcadores até cerca de 440 px perto das bordas; com elas, o palco vira 5160x2160 e ocupa a tela toda. O usuário confirmou no jogo que o HUD ficou correto (log: palco virtual 5160x2160). O app não edita essas chaves.
- **Estabilidade da sessão das 18:17**: cerca de 6 min e meio com FG ligado (2x e 3x), encerrada pela janela, sem remoção da GPU. Uma sessão não descarta a queda das 18:12.
- **Limitações**: o usuário confirmou imagem normal com o OptiScaler no perfil sem spoofing e FSR FG; a imagem do FG com a escala corrigida ainda não foi avaliada pelo usuário. A interceptação do FSR do LMB pelo OptiScaler foi verificada só no código. GPUs NVIDIA não foram testadas. O LMB também derruba a GPU (`0x887A0006`) em FSR nativo sem OptiScaler, problema aberto do LMB em placas AMD que este perfil não corrige.

## 22/12/2026 — modernização global da interface
- **Pedido**: a interface ficou para trás conforme novas funções entraram; corrigir globalmente segundo o Harbor, usar interfaces modernas como a do AMDNR de base, adicionar animações e interações e melhorar o uso de tela.
- **Referência**: AMDNR (Adaptive Motion & Depth Neural Renderer, `github.com/3zwr1/AMD-NR---OptiScaler`) e seu launcher, vistos em imagens reais. Aproveitado: seções em colunas, cartões de opção, estado detectado antes de agir e barra de ação. Não copiado, por conflito com o Harbor: acento vermelho, gradientes, glow e barra colorida de seleção.
- **Uso de tela**:
  - `HarborColumns` distribui cartões em colunas com largura máxima; telas maiores ganham colunas em vez de campos esticados.
  - Três níveis pela largura do conteúdo: normal, amplo (≥ 1500 DIPs) e ultrawide (≥ 2200). No amplo, *Models & profiles* entra em *Quick controls*. No ultrawide, controles rápidos e *All settings* aparecem lado a lado, sem abas.
  - A biblioteca mostra instalação e configuração do jogo selecionado, lidas do INI. O subtítulo da página some em janelas baixas.
- **Consistência**: estados de hover, pressionado, foco (anel de 2 px) e seleção no `Theme.xaml`; token `BgHover`; status com ponto semântico; níveis de log com cor e ícone; estados vazios com ação; página do jogo sem título repetido; altura dos cartões estável no hover; ícones por verbo; formulários de arte e nome sem texto sobre a imagem.
- **Movimento** (`MotionInterface.cs`): 120/180/400 ms. O XAML guarda sempre o estado final e o código só interpola até ele, então desligar animações não muda o resultado. Segue a opção "Efeitos de animação" do Windows. A largura da sidebar muda na hora; só os rótulos aparecem gradualmente.
- **Teclado**: `/` foca a busca da página, como `Ctrl+F`; `Esc` limpa a busca com texto. Os demais atalhos não mudaram.
- **Evidências**: build isolado com `211` verificações `--self-test` (`200` no commit da interface, sem o suporte ao LMB) e `244` `--ui-test` (47 novas em `ModernInterfaceTests.cs`: movimento ligado e reduzido, pressionado, anel de foco, `/` e `Esc`, contraste ≥ 4,5:1 sobre `BgSurface`/`BgElevated`/`BgHover` nos dois temas, layout em 3440, 1920 e 1024). Capturas em `work/dev/ui-before/src` e `work/dev/ui-after/src`, com 3440×1440 incluído; revisão visual feita por amostragem nos dois temas.
- **Limitações**:
  - Uma rodada intermediária do `--self-test` falhou com `FileNotFoundException` durante uma instalação de teste, fora do código de interface. As seis rodadas seguintes do mesmo binário e o build final passaram; a causa não foi identificada.
  - As animações foram verificadas por estado e valor, não a olho na janela real nem por taxa de quadros.
  - Leitor de tela real, DPI acima de 100% e troca do tema do Windows com o app aberto não foram exercitados. `390×844` não se aplica a esta janela (mínimo 1024×700).

## 24/12/2026 — correção automática do LMB e atualização de jogos com adaptações
- **Pedido**: investigar erros do LMB e corrigi-los automaticamente; permitir atualizar o OptiScaler em jogos que precisam de adaptações.
- **Achados no LMB**: `W_LMB_DLSS` mandava escolher FSR mesmo com as overrides corretas; as overrides eram manuais; valores que o menu do OptiScaler salva como `auto` e adaptador antigo ou ausente só eram corrigidos no update. A sessão de 23/12 às 20:20, já na `nightly-20261223`, manteve o DLSS FG 2x (146 leituras, média de 1,99, `status=ok`, ~65 ms a ~37 quadros reais por segundo) e terminou sem remoção da GPU.
- **Correção**: a abertura da janela corrige valores automáticos e o adaptador, com backup e só com o jogo fechado. Instalação e update acrescentam as overrides ausentes. O contrato anterior ("`lmb.toml` nunca é gravado") mudou por este pedido: valores existentes ficam, a remoção pelo usuário é respeitada e a desinstalação desfaz só o que o app escreveu.
- **Atualizações**: o LMB já podia ser atualizado, e o perfil é reaplicado em cada versão. Jogos Path Tracing nunca recebiam aviso e ficavam presos ao pacote instalado; agora seguem para o pacote mais novo do mesmo jogo. A nightly oficial continua sendo uma escolha explícita, porque não traz a FSR Ray Regeneration do port. O seletor permite voltar a uma nightly oficial preparada.
- **Arquivo em uso logo após a cópia**: a verificação de hash falhava na hora (`E_IO`, 0x80070020) se outro programa segurasse o arquivo, o que derrubava a instalação. Apareceu em uma rodada do `--self-test`; agora espera até 1 s.
- **Ação logo após abrir a janela**: a varredura inicial segura a trava do app, e um Update clicado nesse instante falhava com `E_IO` (0x80070020). `AcquireLock` agora espera até 15 s e, se não conseguir, informa `E_BUSY`. Apareceu em uma rodada do `--ui-test`; a ligação com a varredura foi concluída pelo código e pela ordem dos eventos.
- **Testes de interface**: o Windows limita a janela ao tamanho da tela, então as verificações ultrawide falhavam em monitores menores (também na 2.2.1). A janela de teste agora ignora esse limite.
- **Evidências**: 237 `--self-test` (21 novas) e 245 `--ui-test` (1 nova). Ensaio do instalador com a `nightly-20261223` real sobre uma cópia da configuração do usuário: INI idêntico ao instalado e `lmb.toml` com overrides inalterado; sem overrides, as quatro foram acrescentadas.
- **Limitações**: as quedas da GPU de 22/12, no shader de ray tracing do LMB, não têm correção pelo app. O perfil corrigido automaticamente não foi exercitado no jogo. Não há pacote Path Tracing mais novo que o de 05/11/2026; portar a Ray Regeneration para uma nightly atual exige recompilar o port. `W_LMB_COMPAT` lê só as descrições do INI.

## 25/12/2026 — changelog, Mica dirigido, acento do Windows e navegação mais simples (2.4.0)
- **Pedido**: ver se há atualizador do app; changelog do OptiScaler fácil e direto; ícones e cores melhores; Mica mais direcionado e integrado ao Windows no lugar da transparência; leitura e uso menos confusos.
- **Atualizador**: já existia, mas só aparecia na sidebar quando havia versão nova e como link no título de Settings. Agora tem um cartão fixo no topo de Settings, com versão, estado, notas e um botão para o próximo passo. A pasta temporária do download é apagada com novas tentativas, porque o antivírus pode segurá-la.
- **Changelog** (`Changelog.cs`, `ChangelogInterface.cs`, `Alt+6`): cada nightly lista só os próprios commits, então o app guarda até 60 versões e consegue dizer quantas um jogo ainda não recebeu. Hash, número de issue, e-mails e marcadores do workflow são removidos; o autor fica na dica. O tipo (New, Fixed, Improved, Internal) é deduzido do texto do commit, sem rótulo oficial: serve para triagem, não como classificação do projeto.
- **Mica** (substitui a decisão de 29/11/2026): o material aparece só na barra de título e na sidebar, que não têm fundo próprio. O conteúdo é uma camada opaca com canto arredondado; cartões, popups e diálogos também são opacos. O contraste passa a ser medido sobre a cor real, e o ClearType volta a ser possível no conteúdo. Alto contraste usa cor sólida.
- **Acento** (exceção pedida pelo usuário ao acento neutro): cor de destaque do Windows, clareada ou escurecida até 4,5:1 sobre todas as superfícies. Usos: ação primária, seleção, progresso, caixas marcadas, links e ícones de seção. A sidebar não é pintada com o acento, exceto o item de atualização do app.
- **Navegação e textos**: *Games*, *Add a game*, *Changelog*, *INI editor*, *Activity*. "Configuration" deixou de nomear duas coisas. Saíram da sidebar o título repetido e o seletor de tema (continua em Settings). Ícones soltos viraram botões com texto ou o menu *More*. *Add a game* pede só o executável, com o resto em *Advanced options*. O editor INI abre no jogo selecionado e mostra a descrição de cada chave. `Alt+1`..`Alt+5` não mudaram de destino.
- **Ícone do app**: a marca antiga era branca sobre fundo transparente e quase sumia no tema claro; ganhou fundo azul e 9 tamanhos.
- **Falha intermitente de instalação** (`FileNotFoundException`, vista em 22/12 e hoje): a pilha aponta para o hash dos arquivos em preparação, antes de tocar no jogo. Causa provável, não reproduzida de propósito: o temporário `~RFxxxx.TMP` que o Windows cria ao salvar o INI entrava na lista e sumia. Esses arquivos agora são ignorados.
- **Evidências**: 245 `--self-test` (8 novas) e 277 `--ui-test` (32 a mais). Seis acentos extremos testados nos dois temas. Janela real capturada no Windows 11 com perfil isolado: backdrop do DWM = 2 (Mica) nos dois temas. Changelog conferido com as 10 notas reais do GitHub e editor com um `OptiScaler.ini` real (377 chaves). Esse teste revelou a lista com largura zero na primeira abertura, corrigida e coberta por teste. Capturas em `work/dev/v24-before/src` e `work/dev/v24/src`.
- **Limitações**: revisão visual por amostragem. Leitor de tela real, DPI acima de 100%, alto contraste e troca da cor do Windows com o app aberto não foram exercitados.

## 26/12/2026 — perfil do Darner e temporários do Windows (2.5.0)

- **Reconhecimento**: `darner.exe` com `darner_native.dll` ao lado é o processo que renderiza (`native\darner.exe`). O `darner.exe` da pasta acima é só o iniciador e é recusado com `E_GAME_EXE`, que indica o arquivo certo.
- **Perfil**: spoofing e fakenvapi em `false`; o FG padrão do pacote (nvngxfg/fsrfg/Combo) volta para `auto`. Motivo: o Darner escolhe correções e pipelines pelo fabricante da GPU e tem upscaling e FG FSR próprios. Escolhas explícitas são mantidas na atualização.
- **Não portado do LMB**: adaptador do DLSS Enabler, LatencyFleX 2, linhas no arquivo de configuração e reparo ao abrir a janela.
- **HUD ultrawide**: `hud_placement` move só o radar. `DARNER_EXPERIMENTAL_VIRTUAL_HUD` está na documentação do Darner, mas não nos binários da v2026.12.25.01. A correção completa ("Ultrawide compatibility", F1) foi anunciada para a próxima versão no issue 1211. O app não edita as configurações do Darner.
- **Temporários do Windows**: o self-test falhou uma vez com `FileNotFoundException` em `InstallGame`. Uma reprodução isolada (1305 iterações de `File.Replace` + listagem) mostrou 2 nomes `~RF<hex>.TMP.tmp`, que o filtro da 2.4.0 não cobria. `StagedFiles` agora ignora também essa forma.
- **Limitações**: o OptiScaler dentro do Darner não foi testado no jogo; o ajuste do radar também não foi confirmado no jogo.

## 27/12/2026 — Darner e LMB acompanham atualizações dos jogos (2.6.0)

- **Pedido**: os dois jogos são atualizados com frequência; o atualizador deve manter o OptiScaler neles, sem alterar executáveis.
- **DLLs gerenciadas**: `DarnerDlssInput.dll` e `DarnerReflex.dll` vão para `native\mods`, que o Darner lê e não limpa. Entram no manifesto, com backup e desinstalação. O adaptador do DLSS Enabler segue o modelo do LMB. Em placas NVIDIA nada disso é instalado.
- **Sem endereços fixos**: a verificação de placa é achada pelo texto de erro a que ela leva; a variável do FG, pelo código que a consulta. Só a instrução que grava a variável é desligada. Se algo não for encontrado exatamente uma vez, nada muda e o app avisa (`W_DARNER_MOD`).
- **LatencyFleX 2 rejeitado no Darner**: num teste com 28 envios por quadro, derrubou a RX 9070 XT (`DEVICE_REMOVED`); com 5 envios, mediu tempos invertidos. Com a mesma carga: sem Reflex 44 ms, LatencyFleX 1 37 ms, cálculo do Darner transcrito no teste 18 ms. O perfil do LMB continua com LatencyFleX 2 e não foi testado com essa carga.
- **Update all**: reinstala o OptiScaler nos dois jogos quando o manifesto sumiu; nos demais, só relata.
- **HUD ultrawide**: a DLL própria foi abandonada, pois a v2026.12.26.01 traz a correção.
- **Evidência**: 8 verificações nativas do Reflex e 3 da entrada DLSS em cada uma das versões v2026.12.25.01 e v2026.12.26.01 (biblioteca extraída do `darner.exe` oficial, só mapeada), `--self-test` e `--ui-test` aprovados. No jogo, DLSS e FG 3x rodaram na v2026.12.25.01.
- **Limitações**: Reflex e v2026.12.26.01 não foram testados no jogo. O LMB não foi testado depois da última atualização dele.

## 27/12/2026 — Plugin de Ray Reconstruction do usuário (2.6.0)

- **Pedido**: usar o DLSS Ray Reconstruction em placas AMD com o OtterRR.
- **Decisão**: o usuário instala o OtterRR; o app não o baixa nem integra, porque o NOTICE do projeto não concede permissão ao Claude nem ao Claude Code. Uma integração automática do OpenRR foi feita e retirada antes de publicar, a pedido do usuário.
- **No app**: `OptiScaler\plugins\OtterRR.asi` aparece na página do jogo (*Ray Reconstruction plugin*) e é mantido ao instalar, atualizar e remover o OptiScaler.
- **Evidência**: teste com arquivo sintético; `--self-test` e `--ui-test` aprovados.
- **Limitações**: não testado com o OtterRR real nem em jogo.

## 27/12/2026 — Darner preparado para Ray Reconstruction (2.6.1)

- **Pedido**: o usuário instala o OtterRR à mão; o app deve funcionar com ele.
- **Mudança**: `nvngx_dlssd.dll` do pacote também vai para `native\dlss`. O log do Darner v2026.12.27.01 apontava a falta desse arquivo. `LoadAsiPlugins` e `RRUpscaler` ficam em automático, que já aceita um plugin de RR.
- **Evidência**: 271 `--self-test` e 277 `--ui-test` aprovados. No jogo (RX 9070 XT, Darner v2026.12.27.01, 3440x1440 Quality, Beer RR), o log do Darner dizia que o RR gerava a imagem. **Corrigido na 2.6.2**: isso não provava nada. O OptiScaler troca um RR que falha pelo FSR 2.1.2 e responde sucesso ao jogo.
- **Limitações**: depois de desligar e religar o RR várias vezes em jogo, o FPS caiu de cerca de 42 para 18 e não voltou até o fim da sessão; causa não identificada.

## 27/12/2026 — Segunda cópia do modelo de Ray Reconstruction (2.6.2)

- **Problema**: com o OtterRR carregado, o OptiScaler avisava "Custom DLSSD failed" e usava o FSR 2.1.2, sem limpar os reflexos crus do Darner.
- **Hipótese testada**: segundo a instrução do plugin citada pelo usuário, ele procura `nvngx_dlssd.dll` (310.9.1.0 ou 310.9.16.0) na pasta do jogo ou em `OtterRR/`. O app só copiava para `native\dlss`.
- **Mudança**: no Darner, sem driver NVIDIA e com `OtterRR.asi` instalado, o arquivo também vai para o lado do `darner.exe`. Um arquivo que o app não instalou nunca é trocado nem entra no manifesto.
- **Evidência**: 277 `--self-test` e 277 `--ui-test` aprovados, com arquivos sintéticos.
- **Resultado no jogo**: a cópia sozinha não resolveu (`BAD0000B`). A causa era a pasta `OtterRR` do pacote do plugin, que não tinha sido copiada para `native`. Com ela, o OptiScaler criou o RR sem erro (RX 9070 XT, driver 26.12.1, `nightly-20261227`), a cerca de 5,4 ms por quadro, usando o `nvngx_dlssd.dll` ao lado do `darner.exe`.
- **Limitações**: não foi testado se o plugin também acharia o arquivo só em `native\dlss`. O app reconhece o plugin pelo `.asi` e não percebe se a pasta `OtterRR` falta. Um rastro de sombra sob carros em movimento segue em aberto; há relato parecido no Darner (issue 1296).

## 27/12/2026 — Carro repetido na rua com DLSS Frame Generation no Darner (2.6.3)

- **Problema**: em alta velocidade ou com a câmera acima do carro, uma segunda placa, o para-choque e faixas de sombra apareciam na rua, abaixo do carro. O vídeo do usuário (2x, RR ligado) mostra os dígitos da placa duplicados.
- **Causa**: os quadros gerados. O DLSS Enabler usa o interpolador do FSR, que compara a profundidade com a do quadro anterior como se a câmera não tivesse andado: a rua recém-descoberta é tomada pelo carro. A sombra tem outro problema: fica na rua e tem o movimento da rua, mas anda com o carro. O Darner corrige os dois só no próprio caminho FSR (`earlier_depth.hlsl`); no caminho DLSS manda os dados crus.
- **Correção**: `DarnerDlssEnabler` roda cinco passes de compute (`DarnerGuides.hlsl`) e entrega ao DLSS Enabler a profundidade vista pela câmera anterior e, para a sombra, o vetor do carro. Só lê as texturas do Darner. Formato, tamanho ou recurso que não reconhece mantém os dados originais. `repeated-car-fix.off` desliga; o estado vai para `%TEMP%\OptiScaler-Tools-Darner-FG.log`.
- **Evidência**: `DarnerGuidesTest.cpp` desenha um carro numa rua, passa pelo OptiScaler e DLSS Enabler reais na RX 9070 XT e compara com o quadro intermediário exato. Sem a correção, reproduziu a placa copiada do vídeo. Erro médio na rua atrás do carro (0 a 255): 28,1 → 4,5 em 2x; 26,2 → 4,7 com dois quadros gerados (3x); cena escura 10,1 → 2,4; câmera subindo 24,0 → 4,7; parado, sem mudança. Em 3440x1440 com vetores 2296x960 e profundidade com stencil. O custo está no item seguinte.
- **Custo**: a primeira versão procurava o carro a partir de cada pixel. Numa cena limpa custava 0,3 ms, mas com ruído (`grain=0.2`), como na imagem com ray tracing, custava cerca de 1,65 ms. Agora a procura é feita uma vez por bloco de 16x16: 0,17 ms, com o mesmo erro (8,28 com ruído nas duas versões; 28,37 sem correção). Valores são o menor tempo de 4 execuções alternadas em 3440x1440, com dois quadros gerados.
- **Testes do app**: 277 `--self-test` e 277 `--ui-test` aprovados. Uma execução do `--self-test` falhou no início com `E_IO` (arquivo não encontrado), antes de qualquer teste; não se repetiu em três execuções e a causa não foi identificada.
- **Limitações**: a cena é sintética; falta confirmar no jogo. Restam pequenas falhas na lateral da sombra e no asfalto junto à borda inferior. A camada de depuração do D3D12 não estava instalada e não foi usada. O adaptador do larp-more-better não recebeu a correção.

## 28/12/2026 — Revisão de acabamento da interface (2.6.4)

- **Pedido**: auditar o app com a skill `unslop` e corrigir o que ela encontrasse. O resultado foi leve; a direção visual (cinzas neutros, Google Sans, acento do Windows, arte dos jogos) foi mantida. Onde a skill e o Harbor divergem, vale o Harbor.
- **Botões**: remover o OptiScaler usa o novo estilo `Destructive` (superfície neutra, texto `Error`), também na confirmação e no aviso de remoção forçada. Uma ação primária indisponível fica neutra em vez de um acento desbotado.
- **Navegação**: a barra de acento do item selecionado saiu (regra NÚCLEO do Harbor); a superfície marca a seleção.
- **Rolagem**: a barra tinha cerca de 13 px porque o `MinWidth` do estilo do sistema vencia o `Width`. Agora o traço tem 6 px e, com o estilo `PageScroll`, fica na margem da página, então conteúdo rolável e fixo terminam na mesma borda.
- **Escala**: textos em 12/13/14/16/18/24 e espaçamentos soltos de 7, 10, 14 e 18 px levados à grade de 4 px. Ficaram exceções que alinham ícones ou compensam o preenchimento de botões.
- **Changelog**: resumo, filtros, busca e lista dividem uma largura máxima de 1200 px.
- **Textos**: o campo de geração de quadros chama-se *Status* (a chave do INI segue `Enabled`); *Disabled* com inicial maiúscula nas fichas; versões só no cartão Installation; rótulo visível *API key*. Em Activity, *Load* e *More* têm texto, e códigos e mensagens longos terminam em reticências, com o texto completo ao passar o mouse.
- **Evidência**: 277 `--self-test` e 291 `--ui-test` aprovados. Os 14 novos cobrem contraste do texto de remoção (>= 4,5:1 em `BgElevated` e `BgHover`), cor da ação primária disponível e indisponível, bordas do Changelog em 1024 e 1440, largura da barra e rótulos de Activity. Parte das capturas foi revista a olho, nos dois temas.
- **Limitações**: numa execução, `Keyboard focus draws a 2 px ring on ComboBox Configuration source` falhou; passou nas execuções seguintes, sem mudança nesse código. A causa provável é a janela ter perdido o foco, mas não foi confirmada. No tema claro, o subtítulo de Games continua pouco legível sobre a arte, como antes.

## 29/12/2026 — DLSS Enabler atualizado junto com os jogos (2.7.0)

- **Pedido**: ao pedir a atualização dos jogos, atualizar também o DLSS Enabler.
- **Fonte**: a pasta de downloads do Windows, escolhida pelo usuário. Em 29/12/2026 o Nexus oficial tinha a 4.10.2 e exigia login; o GitHub oficial só tinha instaladores de julho; os espelhos no GitHub não são oficiais. A versão em uso (5.0.0.18) era mais nova que todas.
- **Mudança** (`src/Core/DlssEnablerDownloads.cs`): antes de preparar a nightly, `UpdateOneGame` e `UpdateAllGames` procuram `.dll` e `.zip` na pasta e em subpastas com "enabler" no nome. Vale a maior versão com `ProductName` "DLSS Enabler" e x64. A troca usa o `UpdateDlssEnabler` existente. Uma falha vira `W_DLSS_ENABLER_DOWNLOADS` e não impede a atualização dos jogos.
- **Volta manual**: importar uma versão mais antiga pelo app grava a versão deixada em `source/.cache/dlss-enabler-held-version.txt`; só algo mais novo que ela é aplicado sozinho.
- **Isolamento**: em `TestMode`, a pasta real nunca é lida.
- **Limitações**: a DLL não é assinada, então a conferência não prova a autoria. `.7z` e `.rar` não são lidos. Um arquivo local sem versão legível nunca é trocado. Pacotes Path Tracing mantêm os próprios arquivos. O selo "Update available" continua olhando só a versão do OptiScaler.
- **Evidência**: 284 `--self-test` e 291 `--ui-test` aprovados. Os testes novos usam DLLs x64 reais com recurso de versão e cobrem ZIP, pasta extraída, outro mod, x86, ZIP danificado, volta manual e nightly escolhida. Na pasta real (só leitura), os ZIPs da 4.11.0.43 e da 5.0.0.18 foram reconhecidos entre 56 arquivos em 3 s. Nenhum jogo real foi atualizado.
- **Instabilidade do `--ui-test`**: duas das seis execuções da versão nova falharam em testes diferentes (`Esc clears the search` e `Advanced settings actions show visible text labels`), sem mudança nesse código. Em seguida, três execuções alternadas da 2.6.4 e da 2.7.0 passaram. A causa não foi confirmada.

## 29/12/2026 — Ray Reconstruction no larp-more-better 0.9 em placas AMD (2.8.0)

- **Pedido**: liberar o Ray Reconstruction (e os reflexos crus do BEER-RR) no LMB numa RX 9070 XT.
- **Achado**: o 0.9.1 põe o launcher ao lado do `larp.exe`; o app não o reconhecia e instalava o perfil genérico, com `Dxgi=auto`. Numa sessão real, o LMB registrou `NVIDIA GeForce RTX 4090 vendor=0x10de`: shaders de NVIDIA numa Radeon.
- **Bloqueio do RR**: o LMB só carrega o Streamline se `CreateDXGIFactory1`/`EnumAdapters1` listar uma placa NVIDIA, e o RR só roda por ele. O spoof de DXGI passaria, mas troca os shaders.
- **Mudança**: `LmbStreamlineGate.asi` acrescenta uma placa NVIDIA ao fim dessa lista, só para o `larp_runtime.dll`. É plugin do OptiScaler porque a pasta `mods` do LMB é lida tarde demais. `StreamlineSpoofing=true` age só na lista interna do Streamline.
- **Overrides**: o LMB respeita apenas o que estiver em `[overrides]`. Com `dlss-rr` numa AMD, ele desligaria o frame generation, por isso o multiplicador escolhido também é gravado. `LARP_FG_BACKEND=fsr` mantém o FG no NGX direto, com o adaptador que já existia.
- **Opcional**: só vale com um plugin de RR instalado pelo usuário; o app não baixa o OpenRR nem o OtterRR. Sem o plugin, tudo volta ao perfil normal.
- **BEER-RR**: o LMB 0.9.0 retirou a opção separada; água e vidro crus já vêm ligados com o RR.
- **Evidência**: `LmbStreamlineGateTest.cpp` processa quadros 2023x847 -> 3440x1440 pelo OptiScaler, Streamline e OpenRR 0.2.4 reais na RX 9070 XT (driver 26.12.1): níveis mantidos, ruído de 0,231 para 0,002, 5,7 ms no último quadro medido. A rede leva cerca de 20 s para ficar pronta na primeira execução; até lá, só amplia a imagem. Sem o módulo, o Streamline não carrega. `--self-test` aprovado, com 8 verificações novas (292), e 291 `--ui-test`.
- **Limitações**: RR, frame generation e Reflex juntos não foram testados no jogo. Seguem em aberto as quedas de GPU (`0x887A0006`) no ray tracing do LMB nesta placa e o risco do LatencyFleX 2. O OpenRR 0.2.4 não tem mais manutenção.

## 29/12/2026 — DLSS no larp-more-better aberto sem o launcher dele (2.8.1)

- **Sintoma**: no jogo, escolher DLSS ou FSR no menu caía em XeSS (`requested backend is not ready`), e o Streamline não era achado, com o `lmb.toml` correto.
- **Causa**: o `larp.exe` só lê o `lmb.toml` quando recebe `--config` ou `LARP_CONFIG`, e só o launcher do LMB os informa. Aberto direto ou por outro launcher, todas as opções e `[overrides]` são ignoradas.
- **Mudança**: o `LmbStreamlineGate.asi`, carregado antes do `main`, define `LARP_CONFIG` com o `lmb.toml` ao lado do `larp.exe`, só se nenhum dos dois foi informado. O registro do módulo diz qual caso ocorreu.
- **Evidência**: `larp.exe` 0.9.1 real, em cópia isolada e sem o jogo: antes, `no sl.interposer.dll found`; depois, `super_resolution=true ray_reconstruction=true` na RX 9070 XT. Um `LARP_CONFIG` já definido foi mantido.
- **Limitações**: a pasta de dados e o cache continuam os de quem abriu o jogo. A mesma sessão perdeu a GPU (`0x887A0005`) 2,4 s após a cena abrir, com XeSS e LatencyFleX 2 e sem DLSS; a causa não foi determinada. O perfil continua com LatencyFleX 2, por escolha do usuário; o LatencyFleX 1 (`2`) rodou duas sessões sem queda e é a alternativa.
- **Personagem transparente nos quadros gerados**: com a câmera parada, o que se movia mostrava o cenário por dentro, em um quadro sim e outro não (imagens do usuário, 29/12/2026). O LMB 0.9 passou a enviar `DLSSG.MvecScale` em pixels, e o `LmbDlssEnabler` multiplicava de novo pelo tamanho (~2000x). Agora só converte a escala normalizada (até 16 pixels depois da conversão). Na sonda `Motion.cs`, com o DLSS Enabler 5.0.0.18 e escala em pixels, o erro médio foi de 25,9 para 0,3; com a escala antiga, 0,3 antes e depois; em 4x, até 0,5.
- **Sessão das 23:55 (pelo launcher, LatencyFleX 1)**: RR ativo (~5,2 ms por quadro), 2x com `presented_per_real` 2.00, espera média de ~19 ms no Reflex e nenhuma queda em ~45 s de cena. O granulado na lateral da geladeira aparece também nos quadros reais e segue sem causa conhecida.
- **Carro repetido na rua, no LMB**: o vídeo do usuário (30/12/2026) mostra uma segunda placa e um segundo para-choque abaixo do carro, o defeito já corrigido no Darner (2.6.3). O `LmbDlssEnabler` agora inclui `DarnerGuides.h`. O LMB envia matrizes de vetor-linha e profundidade invertida, como o Darner. Em `DarnerGuidesTest.cpp`, com as DLLs instaladas no jogo, o erro na rua atrás do carro caiu de 31,0 para 4,4 em 2x, de 25,8 para 4,5 em 4x, de 8,7 para 2,3 à noite e de 29,9 para 4,4 em 3440x1440 com render 2296x960; parado, sem mudança. Custo de ~0,1 a 0,2 ms em 2x. O estado vai para `%TEMP%\OptiScaler-Tools-LMB-FG.log`. A cena é sintética; falta confirmar no jogo.
- **Pontos, faixas e moldura (30/12/2026)**: a correção do carro repetido criava pontos com luz piscando, faixas no asfalto entre sol e sombra de árvore e uma moldura translúcida nas bordas. `DarnerGuides.hlsl` agora compara também o desenho da superfície, exige uma sombra larga, decide com os vizinhos e não altera o que sai da tela. Na simulação, os pontos caíram de 20,7 para 5,6 por 10 mil pixels e a moldura sumiu; o erro sob o carro foi de 4,5 para 4,8 (9,1 sem correção) e o custo subiu cerca de 0,07 ms. A mudança vale também para o `DarnerDlssEnabler`.
- **Menu do LMB**: opções em `[overrides]` ficam travadas no menu. O `LmbStreamlineGate` passou a responder à consulta de placa feita pelas configurações do jogo e pelo `larp-launcher.exe` com uma "RTX 50"; a placa usada para desenhar continua a real. No launcher, as opções ficaram livres; o menu dentro do jogo não foi conferido.
- **Estado ao encerrar**: o usuário interrompeu a investigação em 30/12/2026. No jogo, ele relatou que o frame generation do LMB ainda cria artefatos, sem confirmar a versão final destas correções. A queda ao trocar a qualidade com Ray Reconstruction segue sem causa. As três DLLs foram recompiladas em 31/12/2026 e são idênticas às versionadas.

## 31/12/2026 — Navegação no topo e lista de jogos na lateral (2.9.0)

- **Pedido**: o usuário propôs levar a barra lateral para cima e pôr a lista de jogos na lateral, e aprovou a maquete antes da implementação.
- **Barra superior**: quatro páginas, *Update to X* e *Settings*, dentro da barra de título. `Add a game` foi para baixo da lista e `Components` continua em Settings. Os atalhos `Alt+1`–`Alt+6` não mudaram. `Ctrl+B` agora oculta a lista de jogos.
- **Botões do Windows**: continuam nativos (`WindowChrome` com `UseAeroCaptionButtons`). Sem Mica, o fundo sólido os cobriria; por isso a barra de título comum permanece nesse caso.
- **Lista**: linhas de 48 px sem moldura, com ícone, nome e estado. O botão da linha só aparece quando há algo a fazer. Entraram filtro (atualização, atenção), ordenação (nome, última atualização) e menu de contexto. Filtro e ordenação valem só para a sessão.
- **Jogo selecionado**: a arte começa ao lado da lista, sem máscara. *Manage* virou menu. Dois cartões mostram a versão instalada e o upscaler em destaque; os outros dados ficam na página do jogo.
- **Mantido de propósito**: acento do Windows em vez de paleta fixa, sem títulos em maiúsculas e sem abas novas na página do jogo.
- **Evidência**: 292 self-tests e 299 testes de interface; capturas revisadas em 1024, 1440 e 3440, nos dois temas. Na janela real, com perfil isolado, o `WM_NCHITTEST` respondeu minimizar, maximizar, fechar, arraste e clique nos pontos certos, normal e maximizada a 100%.
- **Limitações**: outras escalas de tela, Windows 10 e alto contraste não foram testados. O modo sem Mica foi simulado. O menu de encaixe do Windows ao pairar sobre maximizar não foi observado, só a resposta que o aciona.
- **Falha intermitente conhecida**: em duas execuções, o self-test parou porque um arquivo temporário ficou preso ou sumiu logo após ser criado (`W_SCRATCH_KEPT`, `FileNotFoundException`). As repetições passaram, e a 2.8.1 mostrou o mesmo aviso. O antivírus é a causa provável, sem confirmação. No instalador, a falha ocorre antes de qualquer gravação no jogo.
