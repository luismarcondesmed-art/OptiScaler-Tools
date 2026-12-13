# Análise de melhorias — design, automação e configurabilidade

Data: 04/12/2026. Base: código em `src/` (commit `13bfd3d`) e capturas atuais geradas por `--ui-test` isolado em `work/dev/analysis-captures/src/` (Escuro/Claro, 1024–1920 px). Nenhum jogo real foi usado.

Objetivo pedido: um aplicativo **mais automático, direto, fácil e configurável**. As restrições do `AGENTS.md` continuam valendo: WPF/.NET Framework, UI em inglês, CLI, perfis, backups e rollback preservados.

---

## 1. Diagnóstico em uma frase

O motor (instalação transacional, backups, rollback, recuperação) é sólido e bem testado. A interface, porém, expõe esse motor **peça por peça**: o usuário precisa orquestrar manualmente pacote → instalação → configuração → atualização, cada etapa em uma tela separada e sem contexto do jogo.

---

## 2. Problemas de fluxo (o "muito manual")

| # | Onde | O que acontece hoje | Impacto |
|---|---|---|---|
| F1 | Install a game | O botão **Install** fica desabilitado com "Prepare a package first". É preciso ir a *Package updates*, clicar *Prepare nightly*, voltar e instalar. | Duas telas e uma dependência invisível para a tarefa principal. |
| F2 | Install a game | O jogo só pode ser escolhido via **Browse** até o `.exe` correto (ex.: `Binaries/Win64/...-Shipping.exe`). Não há detecção de jogos instalados. `GameTitles.cs` já lê `appmanifest_*.acf` da Steam, mas só para dar nome ao jogo. | É o passo mais difícil para um leigo e o mais fácil de errar. |
| F3 | Installed games | Não há indicação de **"update available"**. As notas de versão são buscadas ao abrir o app, mas não são comparadas com a versão instalada em cada jogo. | O usuário não sabe quando agir; *Update all* é às cegas. |
| F4 | Atualizações | Não há verificação periódica nem política de atualização automática; tudo depende de clique. | Contraria o "mais automático". |
| F5 | Jogo em execução | Instalar ou atualizar pede "Close the game first" em texto, mas o código não verifica processos em execução (não há `GetProcesses`). | Risco de falha com arquivo bloqueado; a responsabilidade fica com o usuário. |
| F6 | Configuration | Para editar o INI de um jogo é preciso sair da biblioteca, escolher *Installed application* e depois escolher o jogo de novo. | Configuração desconectada do jogo que se está gerenciando. |
| F7 | Manage game | São 14 ações planas em 3 grupos. Cada uma (Update, Change proxy, OptiPatcher, Remove) abre **uma tela inteira com um único botão** (ex.: dropdown + checkbox + "Update this game"). | Um clique extra e uma troca de contexto por ação. |
| F8 | Reparos | As opções de recuperação são checkboxes manuais (*Repair / reinstall if manifest or INI is missing*, *Repair loader…*, *Force remove…*). | O app já sabe detectar o problema; deveria sugerir ou aplicar a correção. |
| F9 | Perfis | Existe **um único perfil global** `[ini]` no TOML, aplicado ao preparar pacotes. Não há perfil por jogo nem por GPU, e a GPU não é detectada. | Pouco configurável; o usuário ajusta jogo a jogo no editor. |
| F10 | Settings | *Save preferences* e *Save key* são explícitos; o tema aparece duplicado (sidebar e Settings). | Atrito e redundância. |

---

## 3. Problemas visuais e de informação (o "subotimizado")

Observados nas capturas de 1440×900:

1. **Espaço vazio dominante.** *Install a game*, a tela de ação do jogo, *Manage game* e *Configuration → All settings* usam menos de 30% da área; o resto é fundo. O hero da biblioteca fica vazio sem arte (sem chave SteamGridDB).
2. **Navegação organizada por mecanismo, não por objetivo.** *Package updates* (nightly/Streamline) é encanamento interno exposto como destino de primeiro nível; *Configuration* e *Activity logs* também são globais, quando deveriam estar no contexto do jogo.
3. **Ações iconográficas ambíguas.** O card de jogo mostra 6 ícones sem rótulo (editar, atualizar, trocar, engrenagem, lixeira, mais); *Settings → Advanced* tem 3 ícones soltos. Os nomes acessíveis existem, mas não são visíveis.
4. **Toolbar com ações desabilitadas sempre presentes** (*Update all*, *Remove missing*) e *Refresh* manual, que deveria ser automático.
5. **Feedback fraco de operação.** O resultado aparece numa linha de status de 13,5 px no rodapé e numa barra de 3 px; o log detalhado está em outra página.
6. **Hierarquia do estado do jogo.** "Updated" é um ponto e um texto pequeno; versões e caminho completo competem com o título. Faltam estados claros (atualizado / atualização disponível / precisa reparo / ausente).
7. **Release notes ocupam metade de *Package updates***, uma informação secundária para quem só quer jogos atualizados.
8. **Mica com gradiente** cria ruído visual nas capturas. É uma decisão registrada do usuário (29/11), então fica apenas como ponto de revisão, não de remoção.

---

## 4. Problemas de código que travam essas melhorias

| Ponto | Evidência | Consequência |
|---|---|---|
| Tudo em `static partial class Program` com estado global mutável (`Root`, `Http`, `Settings`, `TestMode`, `SessionOpti`…) | Todos os `.cs` | Difícil rodar tarefas em segundo plano ou em paralelo (fila de operações, checagens automáticas) sem efeitos colaterais. |
| UI construída imperativamente em C#, sem bindings nem view models | `Interface.cs`: 665 linhas, 136 linhas com mais de 200 caracteres, máx. 1.256; 13 métodos `Build*` | Cada mudança visual exige editar linhas gigantes; estados (busy, dirty, seleção) são atualizados à mão via `RefreshState()`. |
| Lógica de negócio dentro de handlers da janela | Ex.: `Interface.cs:549` mistura preparação, seleção de INI e abertura de pasta | Não dá para reutilizar o mesmo fluxo numa automação (agendador, CLI, botão único). |
| Testes de UI como métodos da própria janela (`TestUpdate`, `TestGameLibrary`…) | `Interface.cs`, `Desktop.cs` | Refatorar a janela quebra os testes junto; o acoplamento é alto. |
| Configuração com chaves fixas em código | `Configuration.cs:11-16, 50-55` | Cada nova opção exige mexer no parser, na validação e na UI; não há esquema único. |
| Estilo de código muito denso (vários statements por linha) | Quase todos os arquivos | Revisão e diff difíceis; aumenta o risco de regressão. |

O tamanho total (~470 KB de C#) ainda é gerenciável; dá para refatorar **incrementalmente**, sem reescrever.

---

## 5. Proposta de experiência

### 5.1 Nova estrutura de navegação

```
Library (home)            ← biblioteca com status por jogo
  └─ Game detail          ← tudo do jogo em um lugar (abas)
       Overview | Configuration | Advanced | Appearance
Add game                  ← jogos detectados + "Browse" como alternativa
Activity                  ← fila de operações + logs (secundário)
Settings                  ← automação, perfis, componentes, aparência, armazenamento
```

- **Package updates sai do primeiro nível** e vira *Settings → Components* (nightly, Streamline, pacotes Path Tracing, release notes). O pacote é preparado automaticamente quando necessário.
- **Configuration global sai do primeiro nível.** A edição de pacote/template fica em *Settings → Profiles*; a edição por jogo fica na aba *Configuration* do jogo.
- Atalhos `Alt+1..5` são remapeados para os novos destinos, com documentação atualizada; `Ctrl+F`, `Ctrl+S`, `Esc`, `F1` e `Ctrl+B` são mantidos.

### 5.2 Library

- Grade de cards com capa (fallback: ícone + nome) e **badge de estado**: `Up to date`, `Update available`, `Needs repair`, `Missing`, `Game running`.
- Barra superior contextual: **"Update 3 games"** aparece só quando há atualizações; nada de botões desabilitados fixos.
- Card com **uma ação primária visível** (a mais relevante para o estado: Update / Repair / Configure) e o restante em menu `…`.
- Atualização automática da lista (sem *Refresh*).

### 5.3 Game detail

- **Overview:** título, capa, estado com explicação ("OptiScaler nightly-X installed; nightly-Y available"), botão primário único, saúde da instalação (arquivos íntegros, INI presente, proxy) e o que será feito antes de agir.
- **Configuration:** os quick controls atuais, já apontando para o INI deste jogo, com seletor de perfil ("Using: NVIDIA recommended · overridden: FG output").
- **Advanced:** proxy, OptiPatcher, pacote fixado (pin), reparo, remoção, pasta, perfil salvo, *All settings*.
- **Appearance:** fundo, ícone, nome, SteamGridDB.
- Ações destrutivas ou demoradas usam um **diálogo de confirmação com resumo**, não uma página inteira.

### 5.4 Add game (instalação em 1–2 cliques)

1. O app varre bibliotecas conhecidas: Steam (`libraryfolders.vdf` + `appmanifest_*.acf`), Epic (`%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests\*.item`), GOG (registro `HKLM\SOFTWARE\WOW6432Node\GOG.com\Games`) e pastas extras configuradas pelo usuário.
2. Mostra os jogos encontrados, separando os já gerenciados, e pré-seleciona o executável x64 provável (heurística: `*-Win64-Shipping.exe`, `Binaries/Win64`, PE x64, maior executável), com opção de trocar.
3. **Install** prepara automaticamente a nightly mais recente se não houver pacote, escolhe o proxy automático, aplica o perfil adequado e registra o jogo.
4. *Browse .exe* continua disponível para jogos não detectados.

### 5.5 Automação configurável (Settings → Automation)

| Opção | Valores | Padrão sugerido |
|---|---|---|
| Check for OptiScaler updates | On launch · Daily · Never | On launch |
| When an update is available | Notify only · Update automatically · Ask | Notify only |
| Update games automatically | Off · All managed games · Only selected games | Off |
| Wait if game is running | Skip and retry later · Ask | Skip and retry later |
| Health check on launch | On · Off | On (detecta arquivos apagados por patch e oferece reparo) |
| Repair automatically when safe | On · Off | On (usa a recuperação já existente pelo perfil universal) |
| Scan game libraries | On launch · Manual | On launch |
| Extra library folders | lista | — |

- O **pin por jogo** ("Keep this version") impede a atualização automática daquele jogo.
- O app **detecta processo em execução** pelo caminho do executável antes de instalar ou atualizar e adia a operação, em vez de só avisar em texto.
- Notificações: toast do Windows ou banner no app com resultado por jogo.
- Se no futuro houver modo em segundo plano (bandeja ou tarefa agendada), ele deve ser opt-in e usar o mesmo executável, mantendo o contrato de binário único.

### 5.6 Perfis em camadas

```
Built-in defaults (pacote)  →  GPU profile (auto)  →  Global profile (usuário)  →  Game override
```

- Detectar o fabricante da GPU (DXGI/WMI) e sugerir um perfil: AMD (FSR FG, sem spoofing), NVIDIA (DLSS, spoofing off), Intel (XeSS) — os valores exatos precisam ser validados com a documentação do OptiScaler antes de virar padrão.
- Perfis nomeados, salvos e reutilizáveis ("Competitive", "Max quality"), com export/import em TOML.
- O editor mostra **de onde vem cada valor** (default / perfil / override) e permite "Reset to profile".
- Compatibilidade: o `[ini]` atual do `OptiScaler-Tools.toml` vira o "Global profile" sem migração destrutiva.

### 5.7 Feedback de operações

- **Painel de atividade/fila** (lado direito ou flyout) com progresso por etapa: download → preparação → backup → cópia → verificação, além de *Cancel* quando seguro.
- O resultado fica no próprio card do jogo ("Updated 2 min ago" / "Failed: file locked — Retry").
- Logs completos ficam em *Activity*, com link "View log" a partir de cada resultado.

---

## 6. Proposta técnica (para sustentar o acima)

1. **Camada de serviços** extraída do `Program` estático: `GameService` (detectar, instalar, atualizar, reparar, remover), `PackageService` (garantir pacote, verificar atualizações), `ProfileService`, `LibraryScanner`, `OperationQueue`. O estado global passa para um contexto injetado (`AppContext` com `Root`, `Http`, `Settings`), o que mantém o `TestMode` simples.
2. **ViewModels + bindings WPF** (`INotifyPropertyChanged`, `ICommand`) para Library, Game detail e Settings. Layouts podem ir para XAML carregado em runtime com `XamlReader`, como já acontece com `Theme.xaml`. O build continua só com `csc.exe`, sem SDK novo.
3. **Esquema único de configuração**: cada opção declarada uma vez (chave, tipo, valores, padrão, descrição, seção da UI), usada pelo parser TOML, pela validação e pela tela de Settings.
4. **Fila de operações** com cancelamento e lock por jogo (já existe `LockGameFolder`), consumida pela UI, pela CLI e pelo agendador.
5. **Testes**: mover testes de UI para fora da `MainWindow` (testar view models diretamente), mantendo `--self-test` e `--ui-test`.
6. **Formatação**: uma instrução por linha em arquivos tocados, sem reformatar em massa o que não for alterado, para manter os diffs legíveis.
7. **CLI**: novos comandos refletindo a automação (`--check-updates`, `--scan-games`, `--auto-update`), preservando todos os existentes e os códigos de saída.

---

## 7. Roteiro sugerido

| Fase | Entregas | Risco | Valor |
|---|---|---|---|
| **1 — Ganhos rápidos** | Install prepara pacote automaticamente (F1); badge "Update available" por jogo (F3); checagem ao abrir (F4); detecção de jogo em execução (F5); Settings com autosave e tema só em Settings (F10); rótulos visíveis nos ícones do card e do Advanced | Baixo | Alto |
| **2 — Jogo como centro** | Game detail com abas e configuração embutida (F6, F7); ações em diálogos de confirmação; reparo sugerido automaticamente (F8); Library com estados e ação primária contextual; *Package updates* movido para Settings | Médio | Alto |
| **3 — Descoberta** | Scanner Steam/Epic/GOG + pastas extras; tela *Add game* com seleção de executável sugerida | Médio | Alto |
| **4 — Automação e perfis** | Settings → Automation (políticas, pin por jogo, health check); perfis em camadas com detecção de GPU; fila de operações + notificações | Médio/alto | Alto |
| **Contínuo** | Extração de serviços e view models à medida que cada tela é tocada; esquema de configuração | Médio | Habilitador |

**Status (04/12/2026):** a fase 1 está concluída, exceto pelo item "tema só em Settings", que foi mantido na sidebar por ser assinatura do guia Harbor. Detalhes e evidências estão em `DESIGN-DECISIONS.md`.

**Status (13/12/2026):** a fase 2 está em andamento. A parte 1 está concluída: página do jogo com abas, reparo sugerido e ação contextual na biblioteca. Faltam os diálogos de confirmação para as ações restantes e a saída de *Package updates* da sidebar para Settings → Components.

Cada fase deve seguir a verificação do `AGENTS.md`: build isolado, `--self-test`, `--ui-test`, capturas nos dois temas e registro em `DESIGN-DECISIONS.md`.

---

## 8. Pontos que precisam de decisão sua

1. **Ordem das fases**: começar pelos ganhos rápidos (fase 1) ou direto pela reestruturação jogo-como-centro (fase 2)?
2. **Nível de automação padrão**: só notificar, ou atualizar jogos automaticamente por padrão?
3. **Segundo plano**: aceitar um modo bandeja/tarefa agendada (opt-in) ou manter tudo apenas com o app aberto?
4. **Mica**: manter o fundo translúcido atual ou voltar às superfícies sólidas nas telas operacionais, como recomenda o guia Harbor?

## Limitações desta análise

- Baseada em leitura de código e capturas com fixtures. Não foi usado nenhum jogo real nem rede real.
- Caminhos de manifesto da Epic/GOG e perfis por GPU são propostas a confirmar na implementação.
- Não houve teste com usuários; os pontos de atrito vêm de inspeção heurística.
