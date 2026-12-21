# Diário de uso local — como ler e usar

O app grava um diário de uso e desempenho em `output/.logs/usage/usage-AAAA-MM.jsonl`. Ele serve para planejar otimizações a partir do uso real. O diário fica apenas neste PC e nada é enviado.

- **Ligado por padrão.** Para desligar, use `app.usage_log = false` em `OptiScaler-Tools.toml`.
- **Retenção.** Arquivos de mês com mais de cerca de 180 dias são apagados na inicialização.
- **Custo.** As linhas ficam numa fila em memória e são gravadas a cada 5 s, fora da thread da interface. Se a pasta falhar 5 vezes seguidas, o diário se desliga sozinho naquela execução.
- **Testes.** `--self-test` e `--ui-test` não gravam no diário.

## Relatório

- Na interface: **Activity logs → Open usage report** (ícone de gráfico). O relatório cobre os últimos 30 dias e é aberto em `usage-report.md`.
- Na linha de comando:
  ```powershell
  .\OptiScaler-Tools.exe --usage-report --days 30
  ```

O relatório traz estas seções:

| Seção | O que mostra |
|---|---|
| Overview | Execuções, dias de uso, versões, duração mediana da sessão e execuções sem saída limpa (crash ou processo morto). |
| Startup | Fases da inicialização e o total até a primeira renderização (mediana, p95, máx.). |
| Operations | Cada operação (`game-update`, `game-install`, `storage-optimize`…): contagem, falhas, avisos, tempos e códigos de erro. |
| Responsiveness | Travamentos da thread de UI (≥ 250 ms), agrupados por página e última ação do usuário. Um travamento mais de 30 s depois da última ação aparece como "idle" (por exemplo, a volta de suspensão ou janela minimizada), em vez de ser atribuído àquela ação. |
| UI work timings | Trabalhos medidos: `refresh-games`, `artwork-decode`, `measure-storage`. |
| Network | Latência por host (até os cabeçalhos) e downloads completos com velocidade. |
| How the app is used | Tempo por página e os controles e atalhos mais usados. |
| Warnings and errors | Códigos WARN/ERROR mais frequentes e exceções inesperadas, com a página e a ação que as precederam. |
| Memory | Pico de memória por execução. |
| Storage | Um retrato por dia: total, cache, arquivos antigos, Path Tracing sem uso e espaço recuperável. |
| Library | O último retrato: jogos, atualizações, problemas, arte e métodos de carga. |
| Optimisation hints | Sugestões automáticas: inicialização lenta, operação que falha muito, travamento recorrente, memória alta, espaço recuperável. |

## Formato (schema v1)

Cada linha é um JSON: `{v, ts, run, ver, up, kind, name, ms, data}`.

- `run`: identifica uma execução do app.
- `up`: segundos desde o início da execução.
- `ms`: duração da medida, quando houver.

| kind | name | data |
|---|---|---|
| `app` | `start`, `ready`, `memory`, `exit` | modo e flags, Windows, núcleos; no `ready`, tema, tamanho e DPI; memória e handles |
| `startup` | `process-to-main`, `window-build`, `library-scan`, `refresh-state`, `ini-load` | — |
| `op` | nome da sessão de log | `success`, `warning`, `code` |
| `event` | código WARN/ERROR do log | `level`, `message` (até 240 caracteres), `op` |
| `error` | `E_UI_UNHANDLED`, `E_FATAL`, `E_TASK_UNOBSERVED` | tipo, mensagem, primeiro quadro da pilha, página, última ação |
| `ui` | `stall`, `click`, `page` | página, última ação, controle, origem/destino |
| `perf` | `refresh-games`, `artwork-decode`, `measure-storage` | `items` (quantidade ou px), `reason` |
| `net` | `download`, `GET host/segmento` | `bytes`, `success`, `status`, `cached`, `segmented`, `headersOnly` |
| `storage` | `snapshot` | bytes por categoria |
| `library` | `snapshot` | contagens |

**Privacidade.** A rede registra só host e primeiro segmento do caminho, sem query, tokens ou cabeçalhos. A chave da SteamGridDB nunca entra no diário. Mensagens de aviso podem conter nomes de jogos e caminhos locais, como já acontece nos logs de sessão.

## Como usar para planejar melhorias

1. Depois de uma ou duas semanas, gere o relatório e comece pelas *Optimisation hints*.
2. **Travamentos.** A linha `página · última ação` com maior tempo total indica o trabalho síncrono que deve sair da thread de UI. Candidatos atuais: `measure-storage` ao abrir Settings e a decodificação da arte.
3. **Operações.** Uma taxa de falha alta junto de um código (`E_NETWORK`, `E_PROXY_CONFLICT`…) mostra onde melhorar a mensagem, tentar de novo ou validar antes.
4. **Uso.** Páginas e controles pouco usados podem ser simplificados. Os mais usados merecem atalhos ou destaque.
5. **Armazenamento.** Um crescimento constante de *Reclaimable* sugere automatizar a limpeza.
6. Para análises próprias, as linhas JSONL podem ser carregadas em qualquer ferramenta, ou lidas pelo Claude/Codex direto da pasta `output/.logs/usage/`.
