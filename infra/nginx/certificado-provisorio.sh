#!/bin/sh
# Sem certificado ainda (primeira subida), o Nginx não sobe a porta 443. Gera um
# provisório autoassinado para ele subir e responder o desafio do Let's Encrypt
# na porta 80; o certbot grava o de verdade por cima e o Nginx recarrega.
# Vale para o domínio do Avalia Sales, para os das lojas One Design e One Nesting e para o do site da Avalia.
set -eu
for dominio in "${DOMINIO}" ${DOMINIO_ONE:-} ${DOMINIO_NESTING:-} ${DOMINIO_SITE:-}; do
  pasta="/etc/letsencrypt/live/${dominio}"
  if [ ! -f "$pasta/fullchain.pem" ]; then
    command -v openssl >/dev/null || apk add --no-cache openssl >/dev/null
    mkdir -p "$pasta"
    openssl req -x509 -nodes -newkey rsa:2048 -days 2 -subj "/CN=${dominio}" \
      -keyout "$pasta/privkey.pem" -out "$pasta/fullchain.pem" >/dev/null 2>&1
    echo "certificado provisório criado para ${dominio}"
  fi
done
