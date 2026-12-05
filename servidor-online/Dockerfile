# Contador de online do Launcher do Rafa (Easypanel: App → GitHub, caminho de build /servidor-online)
FROM python:3.12-alpine
WORKDIR /app
# ffmpeg: a miniatura dos vídeos dos ports (videos.py)
RUN apk add --no-cache ffmpeg
# todos os .py (um módulo novo não fica de fora) e os arquivos do painel
COPY *.py painel.html painel.js logo.png mundo.json ./
# Easypanel (Traefik) fica na frente com o HTTPS: o IP de verdade vem no X-Forwarded-For
ENV TRUST_PROXY=1 PORT=8787 PYTHONUNBUFFERED=1 DATA_DIR=/data
# o banco dos relatórios: monte um volume aqui no Easypanel (Mounts → Volume → /data) para não perder num deploy
RUN mkdir -p /data
VOLUME /data
EXPOSE 8787
# sem "USER nobody": o volume do Easypanel chega com dono root, e o banco precisa gravar nele (o contêiner já é isolado)
CMD ["python", "online.py", "--host", "0.0.0.0"]
