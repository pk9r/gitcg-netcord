#!/bin/sh
set -eu

CERT_DIR="/usr/local/etc/haproxy/certs"
CERT_FILE="${CERT_DIR}/localhost.pem"

if [ ! -s "${CERT_FILE}" ]; then
    echo "No TLS certificate found at ${CERT_FILE}; generating local self-signed fallback certificate..."
    mkdir -p "${CERT_DIR}"
    if ! command -v openssl >/dev/null 2>&1; then
        apk add --no-cache openssl >/dev/null
    fi

    TMP_KEY="/tmp/localhost.key"
    TMP_CRT="/tmp/localhost.crt"
    openssl req -x509 -newkey rsa:2048 -nodes \
        -keyout "${TMP_KEY}" \
        -out "${TMP_CRT}" \
        -days 365 \
        -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" >/dev/null 2>&1

    cat "${TMP_CRT}" "${TMP_KEY}" > "${CERT_FILE}"
    chmod 600 "${CERT_FILE}"
    rm -f "${TMP_KEY}" "${TMP_CRT}"
fi

exec haproxy -W -db -f /usr/local/etc/haproxy/haproxy.cfg
