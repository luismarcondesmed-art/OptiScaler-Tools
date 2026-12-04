# OptiScaler Tools — instruções de design

Para alterações de interface, ler:
1. `docs/HARBOR-DESIGN-GUIDE.md` — referência global Harbor v2.1.
2. `docs/PROJECT-BRIEF.md` — contexto e prioridades deste aplicativo.
3. `docs/DESIGN-DECISIONS.md` — adaptações locais e evidências.

Manter a pasta global intacta. Brief, decisões, recursos WPF, testes e capturas específicos pertencem a este projeto. Não preencher o modelo global nem interpretar os caminhos relativos do pacote global como caminhos da aplicação.

Precedência de design: instrução explícita do usuário → regras NÚCLEO do guia → Brief local → regras ADAPTÁVEIS → recomendações de UX, respeitando as instruções de maior prioridade do ambiente.

## Implementação
- A aplicação é C# / WPF sobre .NET Framework, compilada por `src/Build.ps1`. Não adicionar React, CSS ou JavaScript ao aplicativo para aplicar este design.
- Traduzir tokens semânticos para recursos WPF por tema, com referências dinâmicas nos componentes. Implementar Escuro, Claro e Sistema; Sistema acompanha mudanças do Windows e modo manual mantém a preferência.
- Preservar a UI em inglês, os fluxos existentes, atalhos, CLI, perfis de jogos, configurações, backups e contratos de instalação/rollback.
- Topbar sólida/integrada nas telas operacionais; transparência apenas quando justificada sobre imagem de jogo. Não exigir carrossel, ranking ou slides artificiais.
- Paleta estrutural neutra e ação primária de alto contraste. Migrar o acento vermelho atual conforme o guia e registrar exceções justificadas.
- A biblioteca pode usar imagens reais/cached de jogos; atualização, instalação, editor e logs priorizam controles e informação operacional.

## Verificação
- `src/Build.ps1` compila e executa os self-tests existentes; usar `-OutputPath` para um executável de desenvolvimento separado ao validar mudanças.
- Inspecionar os parâmetros de teste de UI em `src/Desktop.cs` e `src/Interface.cs` antes de executá-los; manter testes e capturas isolados de instalações reais.
- Aplicar seção 14.4 do guia: regressões funcionais, teclado/foco, contraste nos dois temas, tema Sistema e revisão visual nos tamanhos aplicáveis. Para WPF, usar ferramentas equivalentes de acessibilidade/UI Automation; axe não analisa a árvore WPF nativa.
- Não declarar checks não executados como aprovados. Atualizar as decisões com evidências e limitações. Não modificar jogos reais ou baixar/instalar pacotes apenas para validar mudanças visuais.

