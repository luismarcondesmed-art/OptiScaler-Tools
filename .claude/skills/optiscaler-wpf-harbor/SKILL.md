---
name: optiscaler-wpf-harbor
description: >-
  Guia de arquitetura visual WPF, sistema de design Harbor v2.1, navegação no topo e lista de jogos lateral,
  temas dinâmicos (System/Dark/Light), acessibilidade UI Automation e validação da seção 14.4
  no OptiScaler Tools. Use antes de modificar telas, controles, estilos XAML ou temas.
---

# Interface WPF, Harbor v2.1 e Navegação Fluent — OptiScaler Tools

Antes de qualquer alteração visual ou de layout, consulte obrigatoriamente:
1. `docs/HARBOR-DESIGN-GUIDE.md` — contrato global Harbor v2.1.
2. `docs/PROJECT-BRIEF.md` — prioridades, fluxos e restrições do OptiScaler Tools.
3. `docs/DESIGN-DECISIONS.md` — histórico de decisões, métricas de contraste e limitações registradas.

Precedência: **instrução explícita do usuário → regras NÚCLEO do guia → `PROJECT-BRIEF.md` → regras ADAPTÁVEIS → recomendações de UX**.

## 1. Mapa dos Arquivos de UI (`src/`)

- `Theme.xaml`: Dicionário base de recursos e `ControlTemplate`s (`TopNavItem`, `TopBarAction`, `ListRow`, `GameRow`, botões, combos, cards e inputs).
- `HarborTheme.cs`: Controlador de temas `System`, `Dark` e `Light`, paleta semântica (`BgSidebar`, `BgPrimary`, `BgSurface`, `BgElevated`, `TextPrimary`, `TextMuted`), reação a `SystemEvents.UserPreferenceChanged` (`AppsUseLightTheme`) e persistência em `%APPDATA%/optiscaler_tool/theme.txt` (`theme-test.txt` em `TestMode`).
- `HarborRefinements.cs` & `CompactInterface.cs`: Ajustes de densidade, cabeçalhos curtos com ícones Fluent, divisores (`GridSplitter`) e organização em duas/três colunas sem rolagem desnecessária em `1024×700` DIPs.
- `MotionInterface.cs`: Movimento (`Motion`, 120/180/400 ms, desligado em `TestMode` e quando o Windows reduz animações) e painéis `HarborColumns`/`BarBelow`. O XAML guarda o estado final; o código só interpola até ele.
- `PagesInterface.cs`: Construção de Components, Install, Library e Logs, níveis de layout (`ArrangeForSize`: normal, amplo ≥ 1500, ultrawide ≥ 2200 DIPs), estados vazios, `Facts`, `StatusLine` e `OptionCards`.
- `NavigationInterface.cs`: Barra superior de 48 px dentro da barra de título (`BuildTopBar`, `ApplyTopBar`, `WindowChrome`), com 4 páginas, *Update to X* e `Settings`; e a lista de jogos lateral (`ArrangeGamePane`, 304 px, 264–480), visível só na biblioteca. Setas esquerda/direita, `Home`/`End` e `Enter` movem entre páginas. Os botões do Windows são desenhados pelo DWM atrás do conteúdo: não pintar fundo na barra e manter `CaptionButtonsWidth` livre. Controle novo na barra precisa de `WindowChrome.IsHitTestVisibleInChrome`, senão só arrasta a janela.
- `Interface.cs`: Construção principal das 6 páginas (Components e Add a game sem item visível na barra; abertas por Settings/`Alt+2` e pela lista/`Alt+3`) (`Games`, `Components`, `Add a game`, `INI editor`, `Activity`, `Changelog`), telas de ação por jogo (`Manage game`) e métodos de teste integrados.
- `ApplicationSettingsInterface.cs`, `ArtworkInterface.cs`, `GameTitleInterface.cs`, `KeyboardInterface.cs` & `RayRegenerationInterface.cs`: Central `Settings`, galeria assíncrona SteamGridDB com thumbs/cache, identificação de títulos, atalhos globais e controles `[FSR-RR]`.

## 2. Regras Críticas de WPF no Projeto

1. **Nunca congelar nem compartilhar instâncias mutáveis em templates estáticos sem referência dinâmica**:
   - Em WPF, `ControlTemplate` e `Style.Setters` podem congelar (`Freeze`) `SolidColorBrush` compartilhados e disparar exceção de somente leitura ao abrir a janela ou trocar de tema com biblioteca preenchida.
   - Use sempre `SetResourceReference(...)` em código C# e `{DynamicResource ...}` em `Theme.xaml` para cores e pincéis controlados por `ApplyHarborTheme()`.
2. **Mica dirigido, superfícies opacas e um acento**:
   - O Mica aparece só na barra superior e na lista de jogos, que não têm fundo próprio; `contentLayer` e tudo dentro dela são opacos. Não voltar a usar tokens translúcidos em conteúdo.
   - `Accent`, `AccentText` e `AccentSoft` seguem a cor de destaque do Windows (`UpdateAccent`, contraste ≥ 4,5:1) e servem para ação primária, seleção, progresso, links e ícones de seção.
   - Telas operacionais (`Components`, `Add a game`, `Changelog`, `INI editor`, `Activity`, `Settings`, `Manage game`) usam superfícies sólidas neutras.
   - Apenas a área hero de `Games` exibe arte paisagem real em opacidade total, separada do painel sólido de detalhes (sem lavagem cinza, blur ou gradiente artificial sobre a arte).
3. **Atalhos e Acessibilidade (`AutomationProperties`)**:
   - Todo botão de ícone (ex.: expandir/recolher menu, atalhos em `Settings`, ações rápidas de card) **deve** definir `AutomationProperties.SetName(...)` e `ToolTip` em inglês.
   - Preservar todos os atalhos existentes:
     - `Alt+1`..`Alt+6`: `Games`, `Components`, `Add a game`, `INI editor`, `Activity`, `Changelog`.
     - `Ctrl+B`: ocultar ou mostrar a lista de jogos.
     - `/` ou `Ctrl+F` (`Esc` limpa a busca com texto): focar busca (`Games`, `Changelog`, `INI editor`, `Activity`).
     - `Ctrl+S`: salvar alterações no editor `.ini`.
     - `Esc`: voltar de tela de ação do jogo para a biblioteca.
     - `F1`: exibir ajuda de atalhos.

## 3. Checklist de Validação Visual e Acessível (Seção 14.4)

Ao alterar a interface:
1. Adicionar ou atualizar verificações automatizadas no método de teste WPF correspondente (executado via `--ui-test` em workspace isolado).
2. Validar nos temas **Dark** e **Light** (e lógica **System**) nas resoluções desktop aplicáveis: `3440×1440`, `1920×1080`, `1440×900` e `1024×768` (respeitando o mínimo `1024×700` DIPs — registrar explicitamente que `390×844` não se aplica a esta janela desktop).
3. Conferir contraste de texto/foco sobre superfícies, ordem de tabulação (`IsTabStop`, foco visível) e ações acessíveis sem depender exclusivamente de hover do mouse.
4. Registrar em `docs/DESIGN-DECISIONS.md` a data, o que mudou, as métricas/testes executados, o caminho das capturas em `work/` ou `docs/design-validation/` e as limitações reais (ex.: leitor de tela real, DPI alto ou mudança ao vivo do tema do Windows se não tiverem sido exercitados manualmente).
