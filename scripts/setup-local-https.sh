#!/usr/bin/env bash
# Creates a certificate for this computer's own address, so the browser can use HTTPS locally.
# It is valid only for "localhost" and cannot sign other certificates.
set -euo pipefail
umask 077
folder="${ZUBECLAIM_SECRETS_DIR:-$HOME/.config/zubeclaim-ai}"
mkdir -p "$folder"
if [ ! -s "$folder/localhost.crt" ] || ! openssl x509 -checkend 604800 -noout -in "$folder/localhost.crt" >/dev/null; then
  openssl req -x509 -newkey rsa:2048 -sha256 -days 365 -nodes -subj "/CN=localhost/O=ZubeClaim AI local development" \
    -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" -addext "basicConstraints=critical,CA:FALSE" \
    -addext "keyUsage=critical,digitalSignature,keyEncipherment" -addext "extendedKeyUsage=serverAuth" \
    -keyout "$folder/localhost.key" -out "$folder/localhost.crt" 2>/dev/null
  echo "A new local certificate was created."
fi
if [ -n "${WSL_DISTRO_NAME:-}" ]; then
  echo "To trust it, run this once in Windows PowerShell and choose Yes:"
  echo "  certutil -user -addstore Root \"\\\\wsl.localhost\\$WSL_DISTRO_NAME${folder//\//\\}\\localhost.crt\""
  thumbprint=$(openssl x509 -noout -fingerprint -sha1 -in "$folder/localhost.crt" | cut -d= -f2 | tr -d :)
  echo "To stop trusting only this certificate later:"
  echo "  certutil -user -delstore Root $thumbprint"
fi
