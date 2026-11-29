# Contador de online do Launcher do Rafa

Mostra na barra de cima do launcher **quantos estão com o launcher aberto** e **quantos estão jogando agora**
(e, passando o mouse, quantos em cada port).

Cada launcher aberto manda, a cada 60 segundos, um "estou aqui" com um código anônimo (sorteado na instalação; não
leva nome, PC nem nada da pessoa), o port escolhido e se o jogo está aberto. Quem some por 2 minutos e meio sai da
conta; quem fecha o launcher sai na hora. Com o contador ligado, o launcher fica perto do relógio enquanto o jogo
roda (para contar quem está jogando) e sai sozinho quando o jogo fecha.

O servidor é um arquivo só (`online.py`), só com o Python 3, sem banco de dados: tudo fica na memória. Reiniciou,
em um minuto a conta volta sozinha.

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

Para atualizar o servidor depois de uma mudança aqui: **Deploy** de novo no Easypanel (ou ligue o deploy automático).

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
| `POST /ping` `{"id":"<32 hex>","port":"nvidia\|amd\|sixmoon\|coolfox","playing":true}` | "estou aqui"; devolve as contas |
| `POST /bye` `{"id":"<32 hex>"}` | saiu do launcher |
| `GET /online` | `{"online":248,"playing":97,"ports":{"nvidia":{"online":120,"playing":50},...},"peak":310}` |

Proteções: cada IP conta no máximo 8 códigos (uma casa com vários PCs passa; inventar códigos para inflar a conta,
não), pedidos com mais de 1 KB são recusados, conexão parada cai em 10 s, e nenhum IP vai para o disco ou para log.
