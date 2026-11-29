# Contador de online do Launcher do Rafa (Easypanel: App → GitHub, caminho de build /servidor-online)
FROM python:3.12-alpine
WORKDIR /app
COPY online.py .
# Easypanel (Traefik) fica na frente com o HTTPS: o IP de verdade vem no X-Forwarded-For
ENV TRUST_PROXY=1 PORT=8787 PYTHONUNBUFFERED=1
EXPOSE 8787
USER nobody
CMD ["python", "online.py", "--host", "0.0.0.0"]
