# Contador de online do Launcher do Rafa

Mostra na barra de cima do launcher, **em tempo real**, quantos estão com o launcher aberto e quantos estão jogando
agora (e, passando o mouse, quantos em cada port), e as **estrelas do GitHub**, iguais para todo mundo.

Cada launcher aberto manda um "estou aqui" com um código anônimo (sorteado na instalação; não leva nome, PC nem nada
da pessoa), o port escolhido e se o jogo está aberto: ao abrir, quando o jogo abre ou fecha, e a cada 25 s. E fica
com uma conexão aberta (`/stream`, Server-Sent Events) por onde o servidor manda a conta nova **na hora** em que
alguém entra, sai, abre ou fecha o jogo. Fechou ou caiu o launcher, a conexão cai e ele sai da conta na hora.
Quem some sem fechar a conexão (versões antigas) sai em 75 s.

As estrelas: o servidor pergunta ao GitHub a cada 2 minutos (uma consulta para todo mundo, em vez de cada launcher
gastar as 60 por hora que o GitHub deixa sem login) e manda junto. Opcional: a variável `GITHUB_TOKEN` (um token
sem permissão nenhuma, só leitura pública) sobe o limite para 5000 por hora.

Com o contador ligado, o launcher fica perto do relógio enquanto o jogo roda (para contar quem está jogando) e
sai sozinho quando o jogo fecha.

O servidor é um arquivo só (`online.py`), só com o Python 3, sem banco de dados: tudo fica na memória. Reiniciou,
em segundos a conta volta sozinha (os launchers reconectam).

## Mapa ao vivo (aba MAPA AO VIVO do painel)

De onde estão as pessoas com o launcher aberto agora: um mapa-múndi com os países pintados pela quantidade de gente
online, as cidades como bolinhas (laranja = jogando) e as listas de países e cidades. Atualiza a cada 10 segundos.

- A localização sai do IP que o `/ping` já traz, numa base que fica no próprio servidor: a **DB-IP IP to City Lite**
  (db-ip.com, licença CC BY 4.0, o crédito aparece no painel). Nenhum IP vai para outro serviço nem é gravado.
- O painel recebe só contas: por país, e por cidade só quando ela tem 3 PCs ou mais.
- Na primeira vez, o servidor baixa a base sozinho (~60 MB, vira ~125 MB em `DATA_DIR/geo`, no volume) e troca pela
  do mês novo quando ela sai. Até lá o mapa diz que está preparando. Nada para configurar.
- O desenho do mapa é o `mundo.json` (Natural Earth 1:110m, domínio público), servido em `/painel/mundo.json`.
- `GET /api/mapa[?port=]` (com a senha ou a chave só de leitura) devolve o mesmo em JSON.

## Whiplash (aba WHIPLASH do painel)

O time do Whiplash publica cada build só como código-fonte, num torrent. Na aba **WHIPLASH**: cole o magnet da build
nova (a versão é sugerida pelo nome do torrent, ex.: `2026.12.05-b1`) e clique em **COMPILAR E PUBLICAR**. O servidor
dispara o workflow **Compilar o Whiplash**, que baixa pelo torrent conferindo peça por peça, compila o AMD e o NVIDIA e
publica `whiplash-amd-v<versão>` e `whiplash-nvidia-v<versão>` com o código-fonte e o `.torrent` (o backup: o
`backup-versoes.ps1` guarda essas releases no seu PC, e o `restaurar-versoes.ps1` publica de novo num repositório
novo). A aba mostra as compilações e as versões publicadas. Não dispara se já tem uma rodando, nem uma versão já
publicada (a não ser marcando "compilar de novo"). Precisa do `GITHUB_TOKEN` (o mesmo do vigia dos ports, Actions: leitura e escrita).

## Reports (REPORTAR UM PROBLEMA, com prints)

No launcher (menu **Reports**), a pessoa conta o que aconteceu e anexa até 4 prints (arrastando, colando com Ctrl+V ou
escolhendo). O launcher manda junto o PC (sem nome), o port e a versão, as configurações, as últimas partidas e o fim do
log do jogo (e do mod menu). Tudo cai na aba **REPORTS** do painel: lá dá para ver os prints e o log, **responder** (a
resposta aparece no launcher da pessoa, em MEUS REPORTS), marcar como resolvido, apagar e **bloquear o PC** de quem
abusar. Com `DISCORD_ALERTS_WEBHOOK`, cada report novo avisa no canal (no máximo 10 por hora).

Contra spam (reportes.py): texto mínimo (uma frase), sem letra repetida sem fim nem links demais; o mesmo report do
mesmo PC é recusado por 7 dias; 2 minutos entre envios; 3 por dia por PC (1 para PC que nunca jogou pelo launcher); no
máximo 3 esperando resposta por PC; 6 por hora por internet; 60 por hora no servidor todo e 400 abertos no máximo.
Prints só com o código do report, até 1 hora depois, e só imagem de verdade. Variáveis (opcionais): `REPORT_PER_DAY`
(3), `REPORT_MAX_PRINTS` (4), `REPORT_PRINT_MB` (8), `REPORT_GLOBAL_HOUR` (60), `REPORT_MAX_OPEN` (400).
Os resolvidos há mais de 180 dias saem sozinhos.

## Relatórios: erros e compatibilidade (painel)

O mesmo servidor guarda, num SQLite:

- **os erros**, agrupados por tipo (os iguais viram uma linha, com a conta, os ports, as placas e as versões, e até
  5 logs de exemplo). Os erros que o launcher já reconhece (falta de memória, placa sem mesh shaders, driver que
  travou, arquivo faltando) chegam sem log, só para a conta;
- **as partidas**: funcionou, caiu no meio ou não abriu, com placa, processador, RAM, port, versão, minutos
  jogados, **FPS médio**, **FPS mínimo** (os 10% piores) e, com a geração de quadros ligada, o **FPS com frame gen** (o launcher lê o que o port escreve no título da janela).

E mostra:

- **`/painel`**: entra com a senha (fica guardada num cookie seguro por 30 dias; **SAIR** apaga). Abas:
  **VISÃO GERAL** (números do período, saúde de cada port, versões que mais falham, PCs por dia, erros mais comuns),
  **COMPATIBILIDADE** (por placa: quantos rodaram, não abriram, caíram, FPS em jogo), **CONFIGURAÇÕES** (o FPS de
  cada configuração em cada placa, a melhor primeiro), **VERSÕES** (como terminaram as partidas em cada versão),
  **MOD MENU** (partidas abertas pelo botão MOD MENU: em quantas o menu ligou e abriu, quantas caíram, quem rodou o
  Diagnóstico e as opções que deram erro dentro do jogo) e **ERROS** (iguais agrupados, com a mensagem e os logs). Filtros de período, port e placa valem para tudo; o
  "online agora" no topo é ao vivo. Funciona no celular. Errou a senha 10 vezes: espera 15 minutos;
- **`/api/resumo?key=SUA_SENHA`** (ou com o cookie do painel): o mesmo em JSON (para analisar);
- **`/compat?gpu=...`** (público, só números juntos): o launcher mostra embaixo de "Sua placa".

## Discord

- **Boletim do dia** (`DISCORD_WEBHOOK`, o canal da comunidade): uma mensagem por dia, às 21h de Brasília
  (`BOLETIM_HORA` muda a hora), com as últimas 24 horas: quantos PCs jogaram, partidas e horas de jogo, o pico de
  online, e para cada port quantas partidas rodaram sem cair, o FPS em jogo (e com frame gen) e a versão mais
  estável, mais as placas que mais jogaram. Só números juntos: nada de erro, log ou dado de alguém. Reiniciar ou
  fazer deploy não manda de novo. Para ver como está agora: `/api/boletim?key=SUA_SENHA` (com `&enviar=1`, manda
  no Discord na hora).
- **Alerta de erro novo** (`DISCORD_ALERTS_WEBHOOK`, opcional, num canal **só da equipe**): só quando aparece um
  **tipo de erro novo**, com o log (os repetidos só somam no painel). Sem essa variável, não sai alerta.

### Configurar no Easypanel (uma vez)

No app `online`:

1. **Environment** (variáveis):
   - `ADMIN_KEY` = uma senha comprida, só sua (é a do painel). Sem ela, o painel fica desligado.
   - `DISCORD_WEBHOOK` = o webhook do canal da comunidade (boletim do dia). **Crie um novo** no Discord
     (Configurações do canal → Integrações → Webhooks) e apague o antigo: o antigo ficou no código público do
     launcher. Este fica só aqui.
   - (opcional) `DISCORD_ALERTS_WEBHOOK` = o webhook de um canal só da equipe, para os alertas de erro novo.
   - (opcional) `BOLETIM_HORA` = a hora do boletim, de 0 a 23, horário de Brasília (padrão 21).
   - (opcional) `PAINEL_LEITURA_KEY` = uma chave só de leitura do painel (16 caracteres ou mais, ex.: gerada num
     gerador de senhas). Com ela no cabeçalho `Authorization: Bearer <chave>`, dá para ler o resumo, os reports (com
     os prints e os logs), os logs de erro e a aba WHIPLASH, e mais nada: não responde, não apaga, não publica. Serve
     para o Claude analisar os reports sem a senha do painel. Sem ela (ou mais curta que 16), fica desligada.
   - (recomendado) `GITHUB_TOKEN` = um token **fine-grained** do GitHub só para o repositório Launcher-do-rafa, com a
     permissão **Actions: Read and write** (GitHub → Settings → Developer settings → Fine-grained tokens). Com ele:
     as estrelas nunca batem no limite do GitHub e o vigia dos ports (`WATCH_WORKFLOWS` no online.py) faz cada workflow
     de backup e de compilação rodar no prazo dele (quase todos de hora em hora): o agendamento do próprio GitHub pula
     a maior parte dos horários. Cada workflow só publica se tem versão nova. Sem ele, só o agendamento.
   - (opcional) Vídeos dos ports (`videos.py`, aba VÍDEOS do painel). Os padrões já servem: `VIDEO_MAX_MB` (300),
     `VIDEO_MAX_APPROVED` (3 por port), `VIDEO_MAX_PENDING` (10 esperando aprovação, somando todos os ports),
     `VIDEO_REPLACE_DAYS` (0 = troca o vídeo quando quiser; ex.: 2 = só a cada 2 dias) e `VIDEO_PIX` (1 = Pix de R$ 1 por envio, com o `MP_ACCESS_TOKEN`; 0 = sem Pix). Os
     arquivos ficam em `/data/videos`: no pior caso, uns 10 GB (24 aprovados + 10 na fila, de 300 MB cada).
   - (opcional) Extras pelo painel (`extras.py`, aba EXTRAS): `EXTRAS_MAX_MB` (2048) por arquivo. Ficam em
     `/data/extras`: o que sobe vai para o rascunho (nenhum launcher vê) e só vai para os launchers ao clicar em
     PUBLICAR. Se o Easypanel recusar um arquivo grande ao subir, aumente o limite de corpo do pedido no domínio dele.
2. **Mounts** → **Add Volume**: nome `dados`, **Mount Path `/data`**. Sem isso, o banco some a cada deploy.
3. **Deploy**.

## Caixinha pelo PayPal (para quem é de fora)

A caixinha de Natal aceita, além do Pix (Mercado Pago, `MP_ACCESS_TOKEN`), doações pelo PayPal, em dólar (`paypal.py`).
Com o launcher em português aparece só o Pix; nos outros idiomas, só o PayPal (se um deles estiver desligado aqui, vale o outro). A pessoa paga na
página do PayPal, no navegador (com a conta PayPal ou com cartão, sem criar conta), e o launcher agradece quando cai,
com o mesmo recado no mural. O valor entra no total da caixinha convertido para reais.

1. Tenha uma conta PayPal **Business** (no Brasil dá para abrir como pessoa física, com CPF).
2. Em developer.paypal.com → Apps & Credentials → aba **Live** → Create App: copie o Client ID e o Secret.
3. No Easypanel, nas variáveis do serviço: `PAYPAL_CLIENT_ID` e `PAYPAL_SECRET`. Opcionais: `PAYPAL_ENV=sandbox` (o
   ambiente de testes do PayPal, com as chaves da aba Sandbox), `PAYPAL_CURRENCY` (padrão `USD`), `PAYPAL_BRL_RATE`
   (a cotação usada no total quando o PayPal não converte, padrão 5,5) e `PUBLIC_URL` (o endereço público do servidor,
   para onde o PayPal devolve a pessoa; sem ela, vale o domínio do pedido).
4. Na conta PayPal, deixe aceitar pagamentos em dólar automaticamente (nas configurações de pagamentos recebidos; o nome da opção muda de vez em quando, procure por pagamentos em outra moeda). Senão, cada doação fica "pendente" esperando você aceitar à mão.

Sem as duas variáveis, o PayPal fica desligado e a caixinha continua só com o Pix. Os pedidos aprovados são cobrados
na volta do PayPal, quando o launcher confere o status e numa ronda a cada 10 minutos (quem fechou tudo antes também).

## Publicar no Easypanel (uns 5 minutos)

1. No Easypanel, abra um projeto (ou crie um, por exemplo `launcher`) e clique em **+ Service → App**.
   Nome: `online`.
2. Em **Source**, escolha **GitHub**:
   - Owner: `RParagon` · Repository: `Launcher-do-rafa` · Branch: `main`
   - **Build Path:** `/servidor-online`

   (Se o Easypanel ainda não tiver acesso ao GitHub, ele pede para conectar. Outra opção: **Git** com a URL
   `https://github.com/RParagon/Launcher-do-rafa.git`, que é público.)
3. Em **Build**, escolha **Dockerfile** (o arquivo já está nesta pasta). Salve.
4. Em **Domains**, adicione um domínio:
   - pode ser o que o Easypanel gera (`online-launcher.xxxx.easypanel.host`) ou um seu (ex.: `online.seudominio.com`,
     apontando o DNS para a VPS);
   - **Port: `8787`** · HTTPS ligado.
5. Clique em **Deploy**. Quando ficar verde, abra `https://<seu-domínio>/online` no navegador: tem que aparecer
   algo como `{"online":0,"playing":0,...}`.
6. Mande esse endereço (`https://<seu-domínio>`) para pôr no launcher (`OnlineUrl` no `Config.cs`). A próxima versão
   publicada já mostra os online.

Para atualizar o servidor depois de uma mudança aqui: **Deploy** de novo no Easypanel (ou ligue o deploy automático
em **Source → Auto Deploy**, que aí cada merge no `main` já atualiza sozinho).

## Sem Easypanel (systemd)

```bash
sudo cp online.py /opt/online.py
sudo tee /etc/systemd/system/launcher-online.service >/dev/null <<'EOF'
[Unit]
Description=Contador de online do Launcher do Rafa
After=network.target

[Service]
ExecStart=/usr/bin/python3 /opt/online.py --host 127.0.0.1 --port 8787
Restart=always
DynamicUser=yes

[Install]
WantedBy=multi-user.target
EOF
sudo systemctl enable --now launcher-online
```

E um proxy com HTTPS na frente (Caddy: `online.seudominio.com { reverse_proxy 127.0.0.1:8787 }`).

## O que o servidor responde

| Pedido | O quê |
|---|---|
| `POST /ping` `{"id":"<32 hex>","port":"nvidia\|amd\|sixmoon\|coolfox\|foxhound","playing":true}` | "estou aqui"; devolve as contas |
| `POST /bye` `{"id":"<32 hex>"}` | saiu do launcher |
| `GET /online` | `{"online":248,"playing":97,"ports":{"nvidia":{"online":120,"playing":50},...},"peak":310,"stars":172}` |
| `GET /extras` | os extras publicados pelo painel: `{"versao":3,"arquivos":[{"caminho":"pasta/x.dll","tamanho":123,"sha256":"..."}]}` |
| `GET /v/<id>` | a página de um vídeo aprovado para compartilhar (no Discord vira um cartão com a capa, o PC e o vídeo tocando). O endereço do link vem de `PUBLIC_URL`, se definido (ex.: `https://online.seudominio.com`); senão, do domínio do pedido |
| `GET /extras/arquivo/<sha256>` | um arquivo da lista publicada (com Range: o launcher continua um download parado) |
| `GET /stream?id=<32 hex>` | `text/event-stream`: `data: <o mesmo JSON>` a cada mudança (e `: ka` a cada 15 s para manter viva) |

Proteções: cada IP conta no máximo 8 códigos (uma casa com vários PCs passa; inventar códigos para inflar a conta,
não), pedidos com mais de 1 KB são recusados, conexão parada cai em 20 s, no máximo 5000 conexões abertas, e nenhum IP vai para o disco ou para log.
