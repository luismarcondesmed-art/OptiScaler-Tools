# Project Brief — OptiScaler Tools

Referência global: `C:/HUB/Codex/_execution/design/docs/HARBOR-DESIGN-GUIDE.md` (v2.1).
Este Brief pertence somente ao OptiScaler Tools. Contexto extraído do README e do código existentes em 03/11/2026; escolhas novas devem ser registradas em DESIGN-DECISIONS.md.

```yaml
nome: "OptiScaler Tools"
plataforma: "desktop-windows"
stack: "C# + WPF / .NET Framework; compilação via src/Build.ps1 e csc.exe"
dominio: "ferramenta-dev + biblioteca de jogos"
objetivo: "Preparar pacotes OptiScaler, gerenciar instalações em jogos e editar OptiScaler.ini com preservação de dados e backups."
publico: "Usuários Windows que configuram upscaling e frame generation em jogos."
idioma_ui: "en"
funcionalidades_prioritarias:
  - "Consultar jogos instalados e acessar ações por jogo."
  - "Preparar/atualizar OptiScaler e Streamline."
  - "Instalar ou atualizar um jogo com proxy e OptiPatcher adequados."
  - "Editar INI com controles rápidos e todos os parâmetros, preservando comentários e valores existentes."
  - "Consultar logs, erros, histórico e configurações."
entidades_principais: [jogos, pacotes-nightly, instalacoes, configuracoes-ini, perfis, sessoes-de-log]
dados_visuais: true
densidade: "media"
navegacao_itens:
  - "Games"
  - "Add a game"
  - "Changelog"
  - "INI editor"
  - "Activity"
acento_de_marca: "cor de destaque do Windows, ajustada para contraste >= 4,5:1; azul do sistema como fallback"
temas: "escuro+claro"
restricoes_tecnicas:
  - "Preservar aplicativo Windows portátil e contratos do executável único/CLI."
  - "Usar WPF; não introduzir runtime web para implementar o design."
  - "Preservar configurações TOML, perfis por usuário, credenciais protegidas e compatibilidade dos dados."
  - "Não alterar operações de instalação, backups ou rollback como efeito de uma mudança visual."
conteudo_critico:
  - "Jogo/caminho de destino e pacote selecionados."
  - "Erros, avisos de compatibilidade e resultados das operações."
  - "Alterações INI não salvas, validação e confirmações de operações destrutivas."
offline: false
```

## Padrões por área
- Biblioteca: imagens de jogos e hero contextual quando houver arte real, com alternativa sem imagem; busca e ações por jogo acessíveis sem hover obrigatório.
- Atualização/instalação: telas operacionais com superfície sólida, ação principal clara, progresso, resultado e recuperação de erro.
- Editor INI: densidade alta nos parâmetros, sem reduzir legibilidade; manter controles rápidos, todos os parâmetros, filtro, descrições e alterações pendentes.
- Logs/setup: listas e filtros, texto técnico selecionável e hierarquia por severidade também textual.
- Nenhum autoplay, ranking ou paginação de destaques é necessário por padrão. Só adicionar padrões se houver função real.

## Fluxos e critérios de aceitação
1. Selecionar jogo → acessar gerenciamento/editor → confirmar destino correto, título e estado da instalação.
2. Preparar pacote → acompanhar progresso → acessar resultado ou erro sem travamento da UI.
3. Instalar/atualizar → manter configurações e backups → mostrar resultado por jogo, inclusive falhas parciais.
4. Editar INI → filtrar/alternar visualização → preservar alterações pendentes → salvar com backup ou mostrar erro de validação.
5. Escolher Escuro/Claro/Sistema → persistir → acompanhar Windows apenas em Sistema.

Estados a preservar: vazio, carregamento, erro, indisponível, sucesso, mudanças não salvas e operações em andamento. Elementos sem ação real não devem ser criados para reproduzir a referência.

## Validação e referências
- Build e self-tests: `src/Build.ps1` (aceita `-OutputPath`). Sem package.json, lint TypeScript ou build web.
- Testes WPF existentes: `src/Desktop.cs`, `src/Interface.cs` e arquivos `*Tests.cs`; verificar parâmetros e isolamento antes de executar.
- Referências do estado anterior: `src/interface-*.png`, `src/Theme.xaml` e `src/Interface.cs`. Capturas existentes não comprovam conformidade com Harbor.
- Validação alvo: teclado, foco, nomes acessíveis, contraste, preferências de tema e capturas em 1920×1080, 1440×900, 1024×768 e 390×844, nos dois temas. Registrar se o tamanho mínimo da janela impedir o viewport estreito e decidir adaptação explicitamente; não alegar suporte mobile.
- Novas evidências: `docs/design-validation/`, com resultado, escopo e limitações.
- Offline: biblioteca/cache e edição local devem continuar utilizáveis sem rede; downloads e busca de arte dependem de conexão.
