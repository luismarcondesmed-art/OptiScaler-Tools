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

