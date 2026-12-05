# LDR CLI

A ferramenta de terminal do Launcher do Rafa para **melhorar o Donnie aos poucos e com segurança**. Testers instalam
versões de teste lado a lado (sem mexer na do launcher), jogam com experimentos A/B às cegas e mandam o resultado; devs
e agentes leem o painel, conferem uma versão antes de publicar e acompanham o que a comunidade dos ports está fazendo.

Só a biblioteca padrão do Python 3.11+: roda no Windows dos testers (`ldr.exe`, um arquivo só) e no Linux dos agentes.

## Começar em 1 minuto (Windows)

1. Baixe o `ldr.exe` da release [`ldr-v*`](https://github.com/RParagon/Launcher-do-rafa/releases) e abra.
2. No menu, escolha **Colocar o LDR no Windows** (ou rode `ldr windows`). Ele copia o `ldr.exe` para
   `%LOCALAPPDATA%\Programs\LDR`, põe essa pasta no PATH e cria **Abrir o LDR aqui** no botão direito das pastas.
   Só no seu usuário, sem administrador; `ldr windows --desfazer` tira tudo.
3. Na pasta do jogo: botão direito > **Abrir o LDR aqui** (no Windows 11, em "Mostrar mais opções"), ou botão
   direito > **Abrir no Terminal** e digite `ldr`. O LDR acha o jogo pela pasta em que foi aberto.

O manual de uso, com tudo isso passo a passo: [docs/manual-ldr.pdf](docs/manual-ldr.pdf).

## O caminho de uma mudança

```
código            experimento          versão de teste          testers                 decisão              estável
asked_for!   ──►  .ldr/experimentos ──► donnieteste-v0.2.2  ──►  ldr jogar --auto  ──►  ldr experimento  ──►  donnie-v0.2.2
(desligada)       ldr experimento novo  (o launcher não vê)      A/B às cegas            resultado            (só essa mudança)
                  ldr release checar                             tabela própria          aprovar/reprovar     ldr avaliar
```

1. A mudança entra no Donnie atrás de uma chave nova e **desligada** (`asked_for!("DONNIE_X")`).
2. `ldr experimento novo` cria `.ldr/experimentos/<id>.toml` (lado A = como hoje, lado B = a mudança).
3. `ldr release checar` confere a regra (uma mudança de comportamento por versão, medição nunca junto) e o Rafa publica
   a versão de **teste** (`donnieteste-v*`): o launcher procura `donnie-v`, então só os testers veem.
4. Os testers jogam com `ldr jogar --auto`: o LDR escolhe o lado que o PC jogou menos e **não diz qual foi**. A partida
   vai para uma tabela só dos testes no servidor, fora do `/recomenda` e das contas públicas do painel.
5. `ldr experimento resultado` junta PC a PC só quem jogou os dois lados e diz `aprovar`, `reprovar`, `atencao` ou
   `faltam_dados`.
6. Aprovada, a chave vira padrão numa versão estável que muda **só isso**; um dia depois, `ldr avaliar` confere nos
   mesmos PCs do painel.

## A tela

`ldr` sozinho abre a tela inicial: o logo, o estado deste PC e do Donnie (versão em uso, canal, perfil, patches,
partidas e um gráfico do FPS delas) e um menu (setas ou número, Enter escolhe, Esc sai; o menu de dev tem mais itens).
Num pipe ou num agente, a mesma tela sai como texto, sem esperar tecla. `ldr ajuda` lista os comandos por grupo.

O visual se ajusta ao terminal: cores de 24 bits no Windows Terminal e no VS Code, 256 ou 16 nos outros, sem cor em
arquivo e pipe (`NO_COLOR` ou `LDR_COR=0` desligam, `LDR_COR=1` força) e só ASCII com `LDR_ASCII=1` ou num console que
não escreve UTF-8. As tabelas medem sem contar as cores e encolhem para caber; spinners e barras de download vão para
o stderr e só aparecem num terminal, então o `--json` dos agentes fica limpo.

## Cada PC é um PC

| Comando | O que faz |
|---|---|
| `ldr pc` | a placa, a família (o que ela tem: mesh shaders, DLSS, geração de quadros, ray tracing), memória, driver, tela, RAM, CPU e a **classe do PC** (ex.: `nvidia-rtx30-12g-32r`, `amd-polaris-8g-16r`), com o que já se sabe para essa máquina |
| `ldr compat` | como cada port e cada versão do Donnie rodam em PCs com a sua placa (abre, caiu, FPS, horas), a versão que menos falhou e a configuração que mais rendeu (painel público) |
| `ldr perfil set DONNIE_X=valor --motivo "..."` | o **perfil deste PC**: chaves que vão em toda partida do `ldr jogar` e que **nenhuma atualização apaga** (ficam na pasta do LDR, com histórico). `perfil opcoes` lista o F1, `perfil sugerir --aplicar` traz a do painel, `perfil exportar`/`importar` passa para quem tem PC parecido (avisa se a classe for outra) |
| `ldr pastas` | todos os caminhos (o PASTAS do launcher, completo), cada um marcado: pode mexer, atualização sobrescreve, progresso, só ler. `--copiar` põe na área de transferência |

`ldr pc` e `ldr doutor` também leem a **memória virtual** (o arquivo de paginação do Windows): os forks de pouca
memória mediram que, com 16 GB de RAM, ela é o que mais evita o jogo fechar sozinho. Com 16 GB e paginação fixa abaixo
de 32 GB, ou desligada, o LDR avisa.

Ordem na partida: perfil, depois o experimento (o teste A/B precisa das chaves dele), depois o `--set`.
`ldr experimento resultado` mostra o veredito **por família de placa** e quais famílias ainda não têm tester pareado:
um resultado sem placas AMD não vale para placas AMD.

## A IA adaptando o Donnie à sua máquina (sem perder nada)

A comunidade já faz: abre o PASTAS do launcher, copia os caminhos, manda para um agente (opencode, Claude Code...) e
pede para ele adaptar o port ao PC. Dá certo (tem gente em RX 580 e GTX 1660), mas a próxima atualização sobrescreve o
que a IA mudou. O LDR faz o mesmo caminho com segurança:

```bat
ldr ia preparar        :: AGENTS.md (máquina, classe, pastas, versões, perfil, última partida, o que o painel sabe da
                       :: sua placa e as regras) + opencode.json e .mcp.json com o MCP do ldr + CLAUDE.md
cd %APPDATA%\ldr\ia && opencode     :: ou claude, ou o agente que você usa
```

- **Configuração** → `ldr perfil` (o agente usa a ferramenta `perfil_definir`): fora da pasta do Donnie.
- **Código** → num checkout, num ramo; `ldr instalar --local <pasta do build>` instala lado a lado (canal `local`, as
  partidas não vão para o painel); `ldr patch salvar meu-ajuste` guarda a mudança fora do checkout; quando sai versão
  nova, `ldr patch checar meu-ajuste` testa numa cópia temporária e `ldr patch aplicar meu-ajuste` cria um worktree
  novo com a versão nova + o patch (os conflitos ficam marcados). Nada de reset, stash ou checkout por cima.
- `ldr ia contexto --copiar` dá o mesmo briefing para colar num chat; `ldr ia guia` mostra o passo a passo e os cuidados.

Cuidados: extensões de "tokens de graça" mandam o seu código e o que a IA lê no PC para servidores de terceiros; pacotes
de skills são instruções de fluxo, não dão privilégio; não rode o agente como administrador nem aprovando comandos
sozinho.

## Para testers

Baixe o `ldr.exe` da release `ldr-v*` (ou rode pelo código: `ldr.cmd`, com Python 3.11+), rode `ldr windows` uma vez
e, na pasta do jogo (botão direito > Abrir o LDR aqui):

```bat
ldr inicio --papel tester --instalar   :: acha o jogo (o mesmo do launcher) e a placa, instala a versão de teste
ldr jogar --auto                       :: joga um experimento às cegas; no fim, uma nota de 1 a 5 (Enter pula)
ldr atualizar                          :: a versão de teste mais nova
ldr usar 0.2.1                         :: voltar para outra versão é instantâneo
ldr doutor                             :: algo errado? confere o PC, o jogo e a conexão
```

- **Seus saves ficam seguros**: antes de cada partida o LDR copia os saves (`%LOCALAPPDATA%\ldr\saves`, as 10 últimas).
- **A instalação do launcher não muda**: as versões do LDR ficam em `%LOCALAPPDATA%\ldr\versoes`, cada uma na sua pasta.
  O cache de shaders e as configurações do F1 são os mesmos do Donnie do launcher.
- **O que vai para o painel** (só com a sua permissão, perguntada uma vez): placa, memória, processador, Windows,
  versão, FPS, se caiu e a linha do erro. Um código aleatório do PC (o servidor guarda o hash) junta os seus dois
  lados. Nada pessoal. `ldr config enviar nao` desliga; sem internet, `ldr enviar` manda depois.

## Para devs e agentes

Com o checkout do [Donnie](https://github.com/RParagon/Donnie) (`--repo <pasta>` ou `ldr config repo_donnie <pasta>`)
e, para ler o painel, a chave só de leitura em `LDR_PAINEL_CHAVE`:

| Comando | O que faz |
|---|---|
| `ldr contexto` | a página que um agente lê antes de mexer no Donnie: regras, versões, PRs, painel, experimentos, planos |
| `ldr painel versoes` | cada versão: PCs, partidas, caiu, não abriu, 10 min+, FPS, RAM, VRAM |
| `ldr avaliar 0.2.1` | a versão contra a anterior **nos mesmos PCs**, com intervalos de 95% e veredito; ignora o "caiu" através das mudanças de medição de `.ldr/medicao.toml` |
| `ldr painel erros` / `placas` | os erros que mais aparecem; como cada placa roda |
| `ldr chaves listar --filtro THIN` | as chaves `DONNIE_*` com o padrão de cada uma (ligada/desligada/valor), o valor do `donnie play` e se estão no F1 |
| `ldr chaves diff donnie-v0.2.0 HEAD` | chaves novas, removidas e padrões trocados |
| `ldr release checar --versao 0.2.2` | as travas antes de publicar (o workflow `LDR` do Donnie roda em todo PR) |
| `ldr release preparar --versao 0.2.2` | o comando do workflow para publicar a versão de teste; **não roda nada** |
| `ldr experimento novo\|validar\|resultado` | os experimentos A/B |
| `ldr forks status` / `novidades --desde 7d` | os forks do VIctory: quem está no ar, versões novas, commits de interesse primeiro |
| `ldr forks portar dono/repo sha` | um commit de um fork pronto para trazer, com o crédito `(From dono/repo sha)`; fora do GitHub, `gtahub:dono/repo` |
| `ldr forks gtahub [--tipo "saiu do GitHub"] [--filtro x]` | o [git.gtahub.st](https://git.gtahub.st): as cópias do que saiu do GitHub nas ondas de DMCA, forks e ports que só existem lá (marca os novos) |
| `ldr backup verificar` | o backup completo do código de cada port (`codigo-<port>`); quem saiu do GitHub segue pela cópia do gtahub |
| `ldr patch salvar\|checar\|aplicar\|listar` | guarda as suas mudanças no código e reaplica na versão nova (worktree novo, sem mexer no seu checkout) |
| `ldr instalar --local <pasta>` | instala um Donnie que você compilou, lado a lado (`<versão>+local.<rótulo>`) |
| `ldr log <arquivo>` | lê o log de uma partida: resultado, linha da queda, endereço conhecido (`docs/crash-addresses.md`), FPS |

Quando um fork some do GitHub, `ldr forks status` e `novidades` passam a ler a cópia dele no gtahub sozinhos (estado
"no gtahub"). Só leitura: o LDR nunca baixa nada de lá. Os ports derivados do VIctory sofreram DMCA: traga **ideias**
(com crédito) e escreva o código no Donnie; não copie arquivos inteiros de um port derrubado.

Todo comando aceita `--json`. Código de saída: 0 ok, 1 `falhou`/`reprovar`, 2 erro de uso, 3 rede, 4 arquivo que não confere.

### MCP

`ldr mcp` é um servidor MCP (stdio) com as ferramentas de leitura e de checagem (nada que publique, instale, jogue ou
mande dados; as únicas que escrevem são `perfil_definir` e `perfil_tirar`, no perfil deste PC). O `ldr ia preparar` já
configura o opencode e o Claude Code; à mão:

```sh
claude mcp add ldr -- python -m ldr mcp          # pelo código, dentro de ldr-cli/
claude mcp add ldr -- C:\caminho\ldr.exe mcp      # pelo ldr.exe
```

## As regras que o LDR aplica (combinadas depois da 0.1.6)

- **Uma mudança de comportamento por versão**, cada uma com a sua chave. Contam: chave nova ligada, padrão trocado,
  opção do `donnie play`, modos ou recomendação do F1. Desligar várias chaves de uma vez para voltar ao que funcionava
  conta como uma reversão só. Pelas travas, a 0.1.6 (cinco chaves ligadas mais a mudança do log de queda) e a 0.2.0
  (o modo Qualidade novo mais o `DONNIE_WINDOW_GROW`) não passariam; a 0.1.7 e a 0.1.8 passam.
- **Nunca mudar a medição junto** (o que o launcher lê para contar quedas e FPS).
- **Decidir pelas métricas que não dependem da medição**: partidas de 10 min ou mais, FPS no mesmo PC.
- **Nada é publicado pelo LDR**: publicar e fazer merge são decisões do Rafa, a cada vez.

## Desenvolvimento

```sh
cd ldr-cli
python -m unittest discover -s tests -t .      # os testes (sem rede, sem jogo)
python -m ldr --help
```

O workflow **LDR CLI** roda os testes no Linux e no Windows e monta o `ldr.exe`; com `publicar`, sai a release
`ldr-v<versão>`, de onde o `ldr atualizar --ldr` se atualiza. O lado do servidor é o `servidor-online/testes.py`
(`POST /teste` público, `GET /api/testes` e `/api/testes/lista` com a chave de leitura).
