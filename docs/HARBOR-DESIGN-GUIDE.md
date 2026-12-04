# HARBOR DESIGN GUIDE — guia gráfico geral (escuro + claro)

> Versão 2.1 · Para agentes de código (Claude Code, GPT Codex) e humanos.
> Este arquivo é a **referência visual**. Não existe imagem anexa: o texto é a fonte de verdade.
> Idioma da interface do projeto: seguir o Project Brief. Idioma deste guia: português.

---

## 0. PROTOCOLO DE USO (leia primeiro)

### 0.1 Ordem de precedência
Quando houver conflito, vence o item de número menor:
1. Instrução explícita do usuário na conversa atual.
2. Regras **NÚCLEO** deste guia (seção 2.1).
3. `PROJECT BRIEF` do projeto (seção 1).
4. Regras **ADAPTÁVEIS** deste guia (seção 2.2).
5. Bom senso de UI/UX, sempre dentro da filosofia da seção 2.

### 0.2 Como o agente deve começar
1. Procure um Project Brief preenchido (arquivo `PROJECT-BRIEF.md`, seção 1 deste arquivo, ou o pedido do usuário).
2. Se faltar informação **essencial** (domínio, plataforma/stack, funcionalidades prioritárias), faça no máximo **5 perguntas curtas** de uma vez. Se o usuário não puder responder, siga em frente com premissas e **liste-as** no relatório final.
3. Escolha o **Perfil de domínio** (seção 3) e os **Padrões de conteúdo** (seção 7) que servem ao produto. Não use um padrão só porque ele existe neste guia.
4. Implemente nesta ordem: tokens → mecanismo de tema → shell → componentes compartilhados → fluxos prioritários → estados → validação → autoauditoria.
5. Entregue **sempre os dois temas** (escuro e claro) com paridade total.

### 0.3 Integração com o repositório
Adicione ao `CLAUDE.md` (Claude Code) e/ou `AGENTS.md` (Codex) do projeto:

```md
## Design
Siga `docs/HARBOR-DESIGN-GUIDE.md` em toda tela/componente de UI.
Brief do projeto: `docs/PROJECT-BRIEF.md`. Precedência: instrução explícita do usuário → NÚCLEO → Brief → ADAPTÁVEIS → recomendações de UX.
Toda UI é entregue em tema escuro e claro. Nenhuma cor fora dos tokens.
```

---

## 1. PROJECT BRIEF (template — copie para `PROJECT-BRIEF.md` e preencha)

```yaml
nome: ""
plataforma: ""            # web | desktop-windows | desktop-multiplataforma | mobile | multiplataforma
stack: ""                 # ex.: React+Vite+Tailwind | Next.js | Electron | Tauri | WPF/WinUI | Flutter | SwiftUI
dominio: ""               # ex.: clínico | financeiro | mídia | produtividade | ferramenta-dev | e-commerce | outro
objetivo: ""
publico: ""
idioma_ui: "pt-BR"
funcionalidades_prioritarias: []   # ordem = prioridade
entidades_principais: []           # ex.: pacientes, protocolos, transações, arquivos
dados_visuais: false               # as entidades têm imagem/capa/thumbnail? (define uso de carrossel de capas)
densidade: "media"                 # alta | media | baixa
navegacao_itens: []                # itens da sidebar, em grupos
acento_de_marca: null              # null = sem acento (padrão). Ou um hex ÚNICO, ex.: "#3b82f6"
temas: "escuro+claro"              # fixo; só altere se o usuário pedir
restricoes_tecnicas: []
conteudo_critico: []               # dados que NUNCA podem ter contraste baixo (clínico, financeiro, legal)
offline: false
```

### 1.1 Regras de preenchimento automático (quando o campo estiver vazio)
| Campo vazio | Premissa padrão |
|---|---|
| `plataforma` | web, desktop-first |
| `stack` | detectar no repositório (package.json, pubspec, csproj…); sem repositório: React + Vite + TypeScript + CSS variables |
| `idioma_ui` | idioma do usuário na conversa |
| `acento_de_marca` | `null` (interface neutra) |
| `dados_visuais` | `false` → **não** usar carrossel de capas nem hero com imagem; usar padrões de lista/resumo |
| `densidade` | `media` |
| `navegacao_itens` | derivar das funcionalidades prioritárias (3–8 itens por grupo) |

---

## 2. FILOSOFIA E CLASSIFICAÇÃO DAS REGRAS

**Functionality first.** A interface deve parecer um produto desktop premium feito por equipe experiente, não um dashboard genérico gerado automaticamente.

**Harbor Dark/Light Minimalism:** superfícies sólidas e neutras; hierarquia por tipografia, espaço e tom de superfície (não por borda, sombra ou cor); ícones lineares discretos; cantos moderados; animações curtas; densidade informacional alta sem poluição visual. Cores adicionais são permitidas para **conteúdo** (imagens, dados), estados **semânticos** (erro/sucesso/aviso/info) e acento funcional de marca conforme 4.4. Nenhuma cor decorativa deve competir com o conteúdo principal.

### 2.1 NÚCLEO — obrigatório em qualquer projeto
1. Dois temas (escuro e claro) com paridade total, via tokens.
2. Nenhuma cor, raio, espaçamento ou duração hardcoded fora dos tokens.
3. Superfícies sólidas e neutras; sem glassmorphism generalizado, glow/neon, gradientes coloridos, sombras profundas.
4. Hierarquia por tipografia + espaço + tom de superfície. Seções separadas por espaço, não por linhas ou caixas.
5. Ícones lineares de **uma única biblioteca** (Lucide por padrão), stroke ~1.75.
6. Item ativo de navegação = superfície elevada arredondada; **sem** barra colorida, **sem** glow.
7. Foco visível, navegação completa por teclado, WCAG 2.2 AA nos dois temas.
8. Movimento curto (120–180 ms) e `prefers-reduced-motion` respeitado.
9. Estados completos: hover, focus-visible, pressed, disabled, loading, vazio, erro.
10. Cartões só quando forem superfície interativa de conteúdo ou agruparem informação relacionada.
11. Dados críticos (ver `conteudo_critico`) nunca em `--text-muted`.
12. Funcionalidade completa antes de acabamento: nada de tela bonita e incompleta.

### 2.2 ADAPTÁVEL — ajustar ao projeto sem pedir permissão
- Largura da sidebar (200–260 px), itens e agrupamentos.
- Presença de hero, carrossel, ranking numerado (só se fizerem sentido para o domínio).
- Densidade (altura de linhas, tamanho de cards), escala tipográfica dentro das faixas.
- Cor de acento da marca (opcional, uma só, uso restrito — ver 4.4).
- Fonte (Inter, Geist ou equivalente sans-serif).
- Controles de janela (apenas desktop/Electron/Tauri).
- Ordem e quantidade de seções da página inicial.

### 2.3 ASSINATURA HARBOR (o que faz o resultado ser reconhecível)
Use o máximo possível **quando aplicável ao domínio**:
- Sidebar escura/clara ~240 px, item ativo em superfície arredondada, grupos separados por espaço.
- Topbar contextual: transparente sobre hero visual; sólida ou integrada ao fundo em telas operacionais, com busca em **pílula** e keycap `/` quando houver busca.
- Destaque de topo em largura total com **fade** para o fundo da página.
- Seções com título à esquerda e **"Ver tudo ›"** à direita.
- Carrosséis horizontais de itens verticais 2:3 (quando houver imagem).
- Ranking com **numerais outline** atrás dos itens (quando houver ranking/prioridade).
- Badges translúcidos sobre imagens; indicadores de paginação em pílula.
- Bloco de usuário no rodapé da sidebar + toggle de tema.

Quando o domínio não tem imagens/ranking, **traduza** a assinatura (seção 3) em vez de omitir a identidade.

---

## 3. PERFIS DE DOMÍNIO (mapeamento de padrões)

Escolha o perfil mais próximo; combine se necessário. Se nenhum servir, crie um mapeamento seguindo a tabela-base.

### 3.1 Tabela-base de tradução
| Padrão Harbor | Função abstrata | Pergunta para traduzir |
|---|---|---|
| Hero | Destaque contextual de maior relevância agora | Qual é o item/estado mais importante para o usuário ao abrir o app? |
| Carrossel de capas | Coleção navegável de entidades | Quais entidades o usuário percorre horizontalmente? |
| Top 10 numerado | Ranking/prioridade ordenada | Existe ordem de importância real e útil? |
| Badge sobre capa | Status/categoria compacta | Qual metadado curto muda a decisão do usuário? |
| "Ver tudo ›" | Acesso à listagem completa | Existe uma lista/tabela completa dessa seção? |
| Busca em pílula + `/` | Busca global rápida | O que é pesquisável? |
| Paginação em pílula | Posição em sequência curta | Há destaques rotativos? |
| "Personalizar página" | Configuração de layout | O usuário pode reordenar/ocultar seções? |

### 3.2 Perfis prontos

**A) Clínico / saúde (UBS, PA, prontuário, protocolos)**
- Hero → *Painel do momento*: paciente em atendimento, alerta de maior prioridade ou plantão atual (sem imagem; superfície `--bg-surface` com fade sutil).
- Carrossel → fila/linhas de **listas densas** (pacientes aguardando, retornos, protocolos recentes). Evitar capas.
- Ranking numerado → **triagem/prioridade** (classificação de risco) apenas se refletir ordem real; numerais outline podem representar posição na fila.
- Badge → status (aguardando, em atendimento, alta) **com ícone + texto**, nunca só cor.
- Densidade: alta. `conteudo_critico`: alergias, doses, sinais vitais, alertas — contraste ≥ 7:1 recomendado, nunca `--text-muted`.
- Cor semântica permitida para risco (vermelho/âmbar/verde) **sempre acompanhada de rótulo/ícone**.
- Foco em velocidade: atalhos de teclado, busca por `/`, poucas telas modais.

**B) Financeiro / gestão**
- Hero → resumo do período (saldo, variação) em tipografia grande, sem gráfico decorativo.
- Carrossel → contas/cartões/metas como cards pequenos; transações como **tabela densa** com numerais tabulares.
- Ranking → maiores despesas/categorias.
- Valores positivos/negativos: sinal (+/−) e ícone, além de cor.

**C) Mídia / catálogo (filmes, música, jogos, livros)**
- Aplicar a assinatura Harbor completa: hero com backdrop, carrosséis 2:3 (ou 1:1 para música), Top 10 numerado, badges.

**D) Produtividade / documentos / notas**
- Hero → "Continuar de onde parou" (último documento, tarefa em andamento).
- Carrossel → documentos recentes com miniatura (se houver) ou lista densa.
- Ranking → tarefas por prioridade.

**E) Ferramenta de desenvolvimento / admin**
- Hero → status do sistema/projeto atual (build, deploy, alertas).
- Carrosséis → raramente; preferir tabelas, logs e painéis divididos.
- Mono-espaçada permitida **somente** em código/logs.

**F) E-commerce / vitrine**
- Hero → campanha/produto em destaque (imagem), carrosséis 2:3 ou 1:1 de produtos, badges de oferta/estoque, ranking "mais vendidos".

### 3.3 Domínio desconhecido
Aplique a tabela-base, documente o mapeamento escolhido em `docs/DESIGN-DECISIONS.md` (3–10 linhas) e prossiga.

---

## 4. DESIGN TOKENS (única fonte de cor)

### 4.1 Camadas
1. **Primitivos** (opcional): paleta bruta neutra.
2. **Semânticos** (obrigatório): `--bg-*`, `--text-*`, `--border-*` etc. — **componentes só usam estes**.
3. **Acento de marca** (opcional): `--accent`, `--accent-fg`, `--accent-soft`.

### 4.2 Tokens semânticos

```css
:root, [data-theme="dark"] {
  --bg-primary:   #101112;
  --bg-sidebar:   #0e0f10;
  --bg-surface:   #191b1d;
  --bg-elevated:  #242628;
  --bg-hover:     #2d3033;
  --bg-input:     rgba(255,255,255,0.06);

  --text-primary:   #f5f5f5;
  --text-secondary: #b8bbbf;
  --text-muted:     #7c8085;   /* ≥ 4.5:1 sobre --bg-primary (verificar) */

  --border-subtle: rgba(255,255,255,0.06);
  --border-focus:  rgba(255,255,255,0.40);

  --btn-primary-bg: #ffffff;  --btn-primary-fg: #101112;
  --rank-stroke:    rgba(255,255,255,0.16);
  --scrim-from:     #101112;
  --overlay-badge-bg: rgba(16,17,18,0.72);
  --overlay-badge-fg: #f5f5f5;

  --semantic-error:   #f0716b;
  --semantic-success: #5cc98a;
  --semantic-warning: #e5b449;
  --semantic-info:    #6fb1e8;

  color-scheme: dark;
}

[data-theme="light"] {
  --bg-primary:   #f7f7f5;   /* off-white neutro; nunca #fff como fundo de página */
  --bg-sidebar:   #efefec;
  --bg-surface:   #ffffff;
  --bg-elevated:  #e6e6e2;
  --bg-hover:     #dcdcd8;
  --bg-input:     rgba(0,0,0,0.05);

  --text-primary:   #141516;
  --text-secondary: #46494d;
  --text-muted:     #6b6f74;

  --border-subtle: rgba(0,0,0,0.08);
  --border-focus:  rgba(0,0,0,0.45);

  --btn-primary-bg: #141516;  --btn-primary-fg: #f7f7f5;
  --rank-stroke:    rgba(0,0,0,0.18);
  --scrim-from:     #f7f7f5;
  --overlay-badge-bg: rgba(16,17,18,0.72);  /* badges sobre imagem ficam escuros nos dois temas */
  --overlay-badge-fg: #f5f5f5;

  --semantic-error:   #b3261e;
  --semantic-success: #1e7a46;
  --semantic-warning: #8a5a00;
  --semantic-info:    #1f5f99;

  color-scheme: light;
}
```

### 4.3 Tokens comuns

```css
:root {
  --radius-sm: 6px; --radius-md: 10px; --radius-lg: 14px; --radius-pill: 999px;
  --space-1: 4px; --space-2: 8px; --space-3: 12px; --space-4: 16px;
  --space-6: 24px; --space-8: 32px; --space-14: 56px;
  --sidebar-width: 240px; --sidebar-width-collapsed: 72px;
  --content-pad-x: 56px;
  --motion-fast: 120ms; --motion-normal: 180ms; --motion-hero: 400ms;
  --ease: cubic-bezier(.2, 0, 0, 1);
  --font-sans: "Inter", "Geist", system-ui, "Segoe UI", sans-serif;
  --font-mono: ui-monospace, "Cascadia Code", "JetBrains Mono", monospace; /* só código/logs */
}
```

### 4.4 Acento de marca (opcional)
Só se `acento_de_marca` estiver preenchido. Regras:
- **Um** acento. Uso restrito: foco secundário, link inline, indicador de progresso, seleção ativa em controles pequenos.
- **Nunca**: fundo de sidebar, item ativo da sidebar, botão primário padrão (continua alto contraste neutro), gradientes, glow.
- Definir `--accent`, `--accent-fg` (texto sobre acento) e `--accent-soft` (fundo a ~12% de opacidade) **para cada tema**, validando contraste.

### 4.5 Validação de tokens
- Medir e registrar no relatório: `text-primary/secondary/muted` sobre `bg-primary`, `bg-surface`, `bg-elevated`; ícones e bordas de componente ≥ 3:1.
- Se um token falhar, **ajustar o token**, nunca colocar cor fixa no componente.

### 4.6 Mecanismo de tema (obrigatório)
- Padrão = `prefers-color-scheme`; seletor manual **Sistema / Escuro / Claro** nas configurações + atalho (sol/lua) no rodapé da sidebar.
- Persistir a escolha; aplicar `data-theme` na `<html>` **antes da primeira pintura**:

```html
<!-- No <head>, antes dos estilos; conteúdo em src/styles/theme-init.js. -->
<script src="/src/styles/theme-init.js"></script>
```

- Quando o modo selecionado for **Sistema**, acompanhar alterações de `prefers-color-scheme` em tempo real. Com preferência manual **Escuro/Claro**, ignorar mudanças do sistema até voltar a **Sistema**.
- Aceitar somente `system`, `dark` e `light`; valor inválido equivale a Sistema. Falha de armazenamento não deve interromper a UI nem impedir acompanhamento do sistema.
- O exemplo usa a chave `harbor-theme`, sincroniza abas e expõe `getPreference()`, `getResolvedTheme()`, `setPreference()` e `destroy()`. Ver README para integração e CSP.

- Transição de tema opcional, ≤ 180 ms apenas em `background-color`, `color`, `border-color`; evitar transição global e desativar com reduced-motion.
- Em stacks sem CSS (WPF, SwiftUI, Flutter): ver seção 12 para o mapeamento de tokens.

---

## 5. TIPOGRAFIA

Fonte: Inter ou Geist (fallback em `--font-sans`). Serifa de display permitida **somente** no wordmark.

| Uso | Tamanho / peso | Observações |
|---|---|---|
| Título de página | 24–28 px / 600 | `letter-spacing: -0.01em` |
| Título de seção | 18 px / 600 | |
| Navegação | 16 px / 500 | |
| Corpo | 15–16 px / 400, `line-height: 1.5` | sinopses: máx. 2 linhas com reticências |
| Secundário | 13–14 px / 400–500 | `--text-muted`, só se não essencial |
| Metadados | 13 px / 500 | separador `•` ou `·` |
| Etiqueta caixa-alta | 11 px / 600 / `letter-spacing: .12em` | badges, selos |

- Nada abaixo de 12 px. Numerais tabulares (`font-variant-numeric: tabular-nums`) em dados.
- Legibilidade vence fidelidade estética.
- Em `densidade: alta`, reduzir apenas espaçamento vertical, **não** a fonte.

---

## 6. SHELL DA APLICAÇÃO

Grid: `[sidebar | área principal 1fr]`, altura `100vh`, sem scroll global; só a área principal rola.

### 6.1 Sidebar
- Largura `--sidebar-width` (ajustável 200–260 px), fundo `--bg-sidebar`, borda direita 1 px `--border-subtle`.
- Topo: wordmark/logotipo à esquerda, padding `24px 28px`.
- Itens: altura ~56 px (48 px em densidade alta), padding horizontal 16 px, gap 6 px, margem lateral 16 px (item ativo não encosta nas bordas), raio `--radius-lg`.
- Ícone 22 px + 14 px de espaço + rótulo 16 px/500 em `--text-secondary`.
- **Ativo:** fundo `--bg-elevated`, ícone e texto `--text-primary`. **Hover:** `--bg-hover` a 60%, 120 ms.
- Grupos por espaço vertical (~24 px), **sem linhas divisórias**. Funções secundárias ao final.
- Lista longa: fade vertical (`mask-image`) no fim, indicando rolagem.
- Rodapé fixo (fora da lista rolável), 13–14 px, `--text-muted`, ícones 18 px:
  - atalho de modo especial (opcional: foco, tela cheia, modo plantão…);
  - **Recolher** → sidebar 72 px, ícones centralizados, tooltip à direita;
  - bloco do usuário: avatar 48 px + nome (15 px/600) + linha de status sublinhada e truncada (ação);
  - toggle de tema.

### 6.2 Topbar
- ~64 px. Transparente quando sobreposta a um hero visual; em telas operacionais (configurações, prontuário, editor ou formulário extenso), usar superfície sólida ou integrada ao fundo principal. Preservar dimensões, tipografia, busca e controles.
- Sobre hero, ao rolar além do destaque: fundo `--bg-primary` a 85% + blur ≤ 8 px + borda inferior `--border-subtle`, somente com contraste garantido. Preferir superfície sólida quando transparência/blur prejudicarem legibilidade ou desempenho. Em telas operacionais, reservar espaço para não encobrir o conteúdo.
- Busca em pílula (~450 px × 44 px, `--bg-input`, lupa 18 px, placeholder `--text-muted`, keycap `/` 20×20 px raio 6 px `--bg-elevated`). Foco: `--border-focus`.
- Direita: perfil/usuários (22 px) e, **somente em desktop empacotado**, controles de janela (20 px, espaçamento 24 px, hover arredondado).
- Em web: omitir controles de janela.

### 6.3 Área principal
- Margens laterais `--content-pad-x` (56 px; 32 px em tablet; 16–20 px em mobile).
- Hierarquia: título → contexto → ações → conteúdo. Seções por espaço (~64 px entre seções).
- Scrollbar fina (6–8 px), thumb `--bg-elevated`, trilho transparente.
- Sem grandes áreas vazias sem propósito; sem dashboards de dezenas de cartões independentes.

---

## 7. CATÁLOGO DE PADRÕES DE CONTEÚDO

### 7.0 Árvore de decisão (escolha do padrão)
```
A entidade tem imagem relevante?
├─ SIM → coleção navegável?  → Carrossel de capas (7.3)
│        há ordem real?      → + Ranking numerado (7.4)
│        item mais relevante?→ Hero com imagem (7.1)
└─ NÃO → lista longa/comparável?  → Lista densa / Tabela (7.5)
         resumo do estado atual?   → Hero sem imagem (7.2)
         detalhe de uma entidade?  → Tela de detalhe (7.6)
         entrada de dados?         → Formulário (7.7)
```

### 7.1 Hero com imagem
- Altura ~480–520 px (1080p), backdrop full-bleed, `object-fit: cover`, à direita/centro.
- Fade para `--scrim-from`: horizontal (opaco no lado do texto, ~90% → 0% em ~55% da largura) + vertical (a base dissolve totalmente em `--bg-primary`, **sem linha de corte**).
- Tema claro: mesmo fade com scrim claro; se o contraste do texto < 4.5:1, aumentar a opacidade do scrim **local**, nunca fixar a cor do texto.
- Conteúdo à esquerda (coluna ≤ 560 px): metadados (13 px) → título/logotipo → descrição (≤ 2 linhas) → ações (margem superior 24 px).
- Ações: primário (48 px, `--radius-md`, `--btn-primary-*`, ícone preenchido permitido) + secundário (48 px, `--bg-elevated` ~70%, ícone info + chevron).
- Selo de reconhecimento opcional no canto inferior direito (rótulo 11 px caixa-alta + subtítulo 13 px + ícone).
- Paginação: quantidade de indicadores igual à quantidade **real** de destaques. Não criar slides artificiais. Com zero destaques, omitir o hero; com um, omitir paginação e rotação. Ativo = pílula 40×6 px `--text-primary`; inativos = pontos 6 px `--text-muted`. Cada indicador é um botão com nome acessível, posição e estado atual; ampliar o alvo clicável sem alterar a marca visual.
- Autoplay **desativado por padrão** em aplicações clínicas, financeiras e de produtividade. Nos demais domínios, só ativar quando justificado no Brief/Design Decisions, com controle explícito de pausar/retomar; intervalo de referência ~8 s e crossfade 400 ms. Pausar em hover/foco e quando a página estiver oculta; respeitar pausa manual e desativar com reduced-motion. Manter navegação manual funcional.
- "Personalizar página" (terciário, ícone lápis 14 px) abaixo, alinhado à direita — **só se houver personalização real**.

### 7.2 Hero sem imagem (painel de contexto)
- Superfície `--bg-surface` (ou apenas tipografia sobre `--bg-primary`), raio `--radius-lg`, padding `--space-6/8`.
- Mesma hierarquia: metadados → título → resumo → ações.
- Opcional: fade sutil da superfície para o fundo na base. **Sem** gradiente colorido, **sem** ilustração decorativa.

### 7.3 Carrossel / seção de coleção
- Cabeçalho: título 18 px/600 + "Ver tudo ›" 13 px/500 `--text-muted` (hover → `--text-primary`, chevron desloca 2 px).
- Itens verticais 2:3 (~156 px; 120–130 px mobile), gap 16 px, raio `--radius-lg`, sem borda/sombra. 1:1 para música/avatares.
- Scroll horizontal com snap, sem scrollbar visível; setas nas bordas no hover/foco; navegação por setas do teclado.
- Badge: pílula 24 px, `--overlay-badge-bg` + blur ≤ 8 px, ícone 12 px + texto caixa-alta 10–11 px/600.
- Legenda: título 13–14 px `--text-secondary` (1 linha), metadado 12 px `--text-muted`.
- Hover: `translateY(-4px)` + `brightness(1.05)`, 180 ms. Foco: anel 2 px `--border-focus`, offset 2 px.
- Sem imagens: usar **cards de conteúdo** com `--bg-surface`, mesmo raio e mesma tipografia.

### 7.4 Ranking com numerais outline
- Item = numeral + capa. Numeral na altura da capa (~220 px), fonte display condensada, **somente contorno** (`-webkit-text-stroke: 3px var(--rank-stroke)`, fill transparente), posicionado **atrás** da capa; a capa cobre ~35–45% da largura do numeral.
- Largura do item ≈ 264 px, gap ≈ 0. Dois dígitos ("10"): reduzir o tamanho para caber.
- Sem imagens: numeral outline + card compacto de texto. Usar **apenas** quando a ordem tem significado real.

### 7.5 Lista densa / tabela
- Linhas 44–52 px, divisão por espaço/hover (`--bg-hover`), linha selecionada `--bg-elevated`.
- Cabeçalho fixo (sticky) em `--text-muted` 12–13 px / 600; ordenação com ícone + `aria-sort`.
- Colunas numéricas à direita, tabulares. Ações por linha no hover/foco **e** acessíveis por teclado.
- Seleção múltipla, filtros em chips, paginação ou virtualização para grandes volumes.

### 7.6 Tela de detalhe
- Cabeçalho (título 24–28 px + metadados + ações), conteúdo em seções com espaço (sem caixas aninhadas), painel lateral opcional em `--bg-surface`.
- Navegação de retorno clara; breadcrumbs somente se a hierarquia tiver ≥ 3 níveis.

### 7.7 Formulário
- Rótulos acima do campo (14 px/500), ajuda 13 px, erro com ícone + texto, agrupamento por seções com título 16 px.
- Campos 40–44 px, ações primárias alinhadas à direita (ou ao final em mobile), `Enter` envia, `Esc` cancela em diálogos.

### 7.8 Estados vazios, carregando, erro
- Vazio: ícone linear + frase curta + ação. Carregando: skeletons `--bg-surface` com shimmer sutil de opacidade (nunca spinner de tela cheia). Erro: ícone + causa + ação de recuperação.

---

## 8. COMPONENTES COMPARTILHADOS

| Componente | Especificação |
|---|---|
| Botão primário | `--btn-primary-bg/fg`, raio `--radius-md`; hover `opacity .92`; pressed `scale .98`; disabled `opacity .4`; loading: spinner 16 px, largura preservada; focus-visible: anel 2 px + offset 2 px |
| Botão secundário | `--bg-elevated`; hover `--bg-hover` |
| Botão terciário | sem fundo; hover muda só a cor do texto |
| Botão destrutivo | secundário + texto `--semantic-error`; confirmação obrigatória para ações irreversíveis |
| Input | 40–44 px, `--bg-input`, borda `--border-subtle`, foco `--border-focus`, validação com ícone + texto |
| Chips/filtros | pílula, `--bg-elevated`, 13 px/500; selecionado = `--btn-primary-bg` + `--btn-primary-fg` |
| Select/Combobox | mesmo estilo de input; lista em popover; busca interna se > 8 opções |
| Toggle/Checkbox/Radio | alvo ≥ 24 px visual (44 px de toque), estado por forma + cor |
| Menus/popovers | `--bg-surface`, borda `--border-subtle`, raio `--radius-md`, sombra ≤ `0 8px 24px rgba(0,0,0,.25)` (escuro) / `.12` (claro); itens 36 px; `Esc` fecha |
| Diálogos/modais | `--bg-surface`, raio `--radius-lg`, overlay `rgba(0,0,0,.5)`, foco preso, retorna foco ao gatilho; modais só quando indispensáveis |
| Toasts | `--bg-elevated`, 3–5 s, ação opcional, `aria-live` polite |
| Tooltips | `--bg-elevated`, 12–13 px, delay 400 ms |
| Tabs | texto 14–15 px/500, ativa = `--text-primary` + indicador 2 px neutro; **sem** acento colorido |
| Badges de status | ícone + texto; cor semântica só como reforço |
| Avatares | circulares, 32/40/48 px; iniciais quando sem imagem |
| Skeleton | `--bg-surface` + shimmer |

Ícones: Lucide, 18–20 px (22 px na sidebar), stroke 1.75; nunca misturar outline e filled (exceções funcionais: play do botão primário, troféu/selo).

---

## 9. MOVIMENTO
- 120–180 ms em `opacity`, `transform`, `background-color`; crossfade do hero 400 ms.
- Hover indica interatividade sem mudar radicalmente a aparência.
- Menus/popovers: fade + `translateY(4px)` em 120 ms.
- `prefers-reduced-motion`: sem `translate`, sem autoplay, crossfade → troca instantânea.

---

## 10. RESPONSIVIDADE
| Faixa | Comportamento |
|---|---|
| ≥ 1280 px | Sidebar persistente 240 px |
| 768–1279 px | Sidebar colapsada 72 px; expansível como overlay |
| < 768 px | Navegação inferior (≤ 5 destinos) + menu "mais"; busca vira ícone que expande; hero ~360 px com scrim reforçado; cards 120–130 px; alvos ≥ 44 px |

- Conteúdo se **reorganiza**, não só encolhe (tabelas → listas de cards no mobile; painéis laterais → telas empilhadas).
- Sem scroll horizontal acidental (apenas nos carrosséis).
- Testar em 1920×1080, 1440×900, 1024×768, 390×844.

---

## 11. ACESSIBILIDADE (WCAG 2.2 AA, nos dois temas)
- Texto normal ≥ 4.5:1; texto grande, ícones e componentes de UI ≥ 3:1 — **medido separadamente** em escuro e claro.
- Texto sobre imagem sempre sobre scrim/fundo garantido.
- Foco visível em tudo; ordem de tabulação lógica; atalho `/` foca a busca; `Esc` fecha overlays; foco gerenciado em modais.
- Carrosséis navegáveis por setas, com rótulos e anúncio de posição ("3 de 10").
- Estado nunca só por cor. Ícones sem texto têm `aria-label`.
- Alvos de toque ≥ 44 px; tamanho mínimo de alvo 24 px em desktop (WCAG 2.5.8).
- `conteudo_critico` (clínico, financeiro, legal): contraste ≥ 7:1 recomendado, tamanho ≥ 14 px, nunca `--text-muted`, nunca só em tooltip.
- Respeitar `prefers-contrast` e zoom até 200% sem perda de função.

---

## 12. ADAPTADORES POR STACK

Princípio: **os tokens da seção 4 são o contrato**. Cada stack só traduz o mecanismo.

| Stack | Como aplicar |
|---|---|
| **HTML/CSS/JS, React, Vue, Svelte** | Variáveis CSS como na seção 4; `data-theme` na raiz |
| **Tailwind** | Mapear tokens em `theme.extend.colors` apontando para `var(--…)`; não usar paleta padrão do Tailwind em componentes; `darkMode: ['selector', '[data-theme="dark"]']` |
| **shadcn/ui, Radix, MUI, Ant etc.** | Permitidos como base de acessibilidade/comportamento, **desde que totalmente estilizados pelos tokens**; estilo padrão da biblioteca não pode aparecer |
| **Electron / Tauri** | Mesma web UI + barra de janela customizada (`-webkit-app-region: drag`), controles de janela na topbar; respeitar tema do SO |
| **WPF / WinUI** | `ResourceDictionary` por tema (`Theme.Dark.xaml`, `Theme.Light.xaml`) com chaves equivalentes (`BgPrimary`, `TextSecondary`…); `DynamicResource` em todos os componentes |
| **Flutter** | `ThemeExtension<HarborTokens>` com `dark`/`light`; `ThemeMode.system`; sem `Colors.*` diretos |
| **SwiftUI / Compose** | Asset catalog / `MaterialTheme` customizado com os mesmos nomes semânticos |
| **Python (Qt, Tkinter, Flet)** | Dicionário de tokens por tema + função `apply_theme()`; QSS/estilos gerados a partir dele |

Regra comum: nomes semânticos idênticos em todas as stacks; nenhum literal de cor/raio/espaço em componentes.

---

## 13. REGRAS NEGATIVAS
Não usar: glassmorphism generalizado; gradientes roxos/azuis ou chamativos; glow/neon; sombras profundas; cartões para tudo; emojis como ícones; tipografia minúscula ou ultrafina; scrollbar chamativa; animações longas; espaçamentos fora da escala; bibliotecas com estilo padrão visível; cores hardcoded; `#fff` como fundo de página no claro; `#000` no escuro; barras de acento coloridas em itens ativos; estados só por cor; ranking/hero/carrossel sem função real no domínio; interface bonita mas incompleta.

---

## 14. PROCESSO DE ENTREGA

### 14.1 Passos
1. Ler Brief → completar com premissas (1.1) → escolher perfil (3) e padrões (7).
2. Criar tokens dos dois temas + mecanismo de tema anti-flash.
3. Implementar shell (sidebar, topbar, área principal).
4. Implementar componentes compartilhados.
5. Implementar fluxos prioritários, **já nos dois temas**.
6. Aplicar estados (hover, focus, pressed, disabled, loading, vazio, erro).
7. Validar nos 4 viewports × 2 temas.
8. **Autoauditoria** (14.2).
9. Relatório final (14.3).

### 14.2 Checklist de autoauditoria
- [ ] Nenhuma cor/raio/espaçamento/duração fora dos tokens (buscar `#`, `rgb(`, `px` soltos).
- [ ] Dois temas com mesma estrutura, densidade e acabamento; sem flash ao carregar.
- [ ] Contrastes medidos e registrados (texto, ícones, bordas de componente).
- [ ] Item ativo da sidebar em superfície elevada, sem barra/glow.
- [ ] Busca em pílula com `/` funcional.
- [ ] Cada padrão usado (hero, carrossel, ranking) tem função real no domínio.
- [ ] Foco visível e navegação por teclado completas; `Esc` fecha overlays.
- [ ] `prefers-reduced-motion` respeitado.
- [ ] Sem scroll horizontal acidental em 390 px.
- [ ] Dados críticos fora de `--text-muted`.
- [ ] Estados vazio/carregando/erro implementados.

### 14.3 Relatório final (curto)
1. O que foi implementado.
2. Premissas assumidas (campos do Brief vazios) e adaptações ao domínio.
3. Padrões Harbor usados, traduzidos ou omitidos (e por quê).
4. Contrastes medidos (escuro e claro).
5. Divergências conhecidas e pendências.

Não considere a tarefa concluída só porque compila ou exibe os elementos esperados.

---

### 14.4 Validação automatizada e visual

Sempre que a stack e o ambiente permitirem, executar e registrar evidências:

**1. Validação estática**
- TypeScript (quando adotado), lint e build sem erros; usar os comandos reais do projeto.
- Identificar tokens inexistentes e valores visuais hardcoded; revisar exceções justificadas, sem falsos positivos em dados, imagens ou regras de layout.
- Verificar componentes compartilhados e consistência entre temas.

**2. Testes funcionais**
- Navegação por teclado; busca, menus, diálogos e formulários.
- Temas: primeira carga, persistência, preferência inválida, armazenamento indisponível, sincronização entre abas, mudança do SO em Sistema e isolamento do modo manual.
- Estados de carregamento, erro e ausência de dados; fluxos prioritários do Brief.
- Hero: 0/1/N destaques, quantidade real de indicadores, controles e políticas de autoplay.

**3. Acessibilidade**
- Executar axe-core ou equivalente na aplicação, nos dois temas; corrigir violações e registrar resultados.
- Medir contraste das combinações efetivamente utilizadas, inclusive hover, foco, seleção, overlays e scrims. Bordas decorativas não são limites funcionais: componentes precisam de identificação e foco com contraste adequado.
- Testar manualmente foco, rótulos, teclado e zoom; automação não comprova acessibilidade completa.

**4. Comparação visual**
- Capturar os dois temas em 1920×1080, 1440×900, 1024×768 e 390×844 (8 capturas por tela relevante).
- Verificar alinhamento, espaçamento, tipografia, densidade e overflow; comparar referências disponíveis e corrigir divergências.
- Se não houver screenshot de referência, usar o contrato textual deste guia e registrar essa limitação.

**5. Critério de conclusão**
- Não declarar testes aprovados sem executá-los; registrar comando, resultado, escopo e evidência.
- Informar testes não realizados e o motivo. Não substituir testes funcionais por avaliação visual.
- Não considerar a interface concluída enquanto existirem falhas críticas conhecidas.
- `node scripts/validate.mjs` verifica este pacote: integridade do contrato, referências de tokens, contraste das combinações básicas e mecanismo de tema em ambiente simulado. Isso **não** executa build/lint/axe nem valida visualmente uma aplicação consumidora.

### 14.5 Esclarecimentos de implementação da v2.1
- O mínimo de 12 px da seção 5 prevalece sobre sugestões de etiquetas de 10–11 px nas seções 5, 7.1 e 7.3. Preservar o estilo caixa-alta, usando token de pelo menos 12 px.
- Valores de medidas neste guia são especificações para criar tokens; não autorizam literais visuais em componentes. Breakpoints e proporções estruturais podem ser declarados em regras de layout, com justificativa.
- `--border-subtle` é decorativo. O exemplo fornece `--border-control` e `--border-focus` opacos para limites funcionais e foco; validar cada uso real.
- Valores de `--text-muted` da seção 4.2 são a referência original. O CSS distribuído usa variantes corrigidas após medição para atingir 4.5:1 também sobre superfícies elevadas/hover; ver relatório de validação e Design Decisions.

---

## 15. CRITÉRIOS DE ACEITAÇÃO
- **Núcleo (2.1): 100% atendido.**
- **Assinatura (2.3): ≥ 80% dos itens aplicáveis ao domínio** presentes ou traduzidos.
- Reconhecível como pertencente à mesma família visual do Harbor, preservando composição minimalista, hierarquia de superfícies, navegação discreta, tipografia e densidade informacional, sem reproduzir componentes incompatíveis com o domínio. Sidebar com seleção arredondada, topbar contextual com busca quando pertinente, fade em destaques visuais, "Ver tudo ›" em coleções e badges sobre imagens quando aplicáveis.
- Paridade total entre temas; navegável por teclado; legível em monitores convencionais.
- Imediatamente utilizável, com funcionalidades prioritárias completas.

---

## ANEXO A — Prompt curto de invocação (colar na conversa)

```
Leia docs/HARBOR-DESIGN-GUIDE.md e docs/PROJECT-BRIEF.md.
Se o Brief estiver incompleto, faça até 5 perguntas essenciais; senão, assuma os padrões da seção 1.1 e liste as premissas.
Implemente a UI conforme o guia, em tema escuro e claro, sem cores fora dos tokens.
Ao final, execute a autoauditoria (14.2), a validação automatizada e visual (14.4) e entregue o relatório (14.3), indicando testes executados e limitações.
```

## ANEXO B — Estrutura sugerida de arquivos

```
docs/
  HARBOR-DESIGN-GUIDE.md      # este arquivo (geral, não editar por projeto)
  PROJECT-BRIEF.md            # específico do projeto (seção 1)
  DESIGN-DECISIONS.md         # mapeamentos e exceções do projeto
src/styles/
  tokens.css                  # seção 4 (ou equivalente da stack)
  theme.js                    # mecanismo de tema (4.6)
CLAUDE.md / AGENTS.md         # trecho da seção 0.3
```
