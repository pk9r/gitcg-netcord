#!/usr/bin/env bash
set -euo pipefail

# Idempotent, non-interactive Linux environment bootstrap for gitcg-netcord.
# Matches versions pinned in Directory.Packages.props and docs/aci-setup.md.

DOTNET_CHANNEL="${DOTNET_CHANNEL:-11.0}"
DOTNET_EF_VERSION="${DOTNET_EF_VERSION:-11.0.1}"
ASPIRE_VERSION="${ASPIRE_VERSION:-17.0.2}"
PWSH_VERSION="${PWSH_VERSION:-7.7.1}"

BASHRC="$HOME/.bashrc"
touch "$BASHRC"
# Allow non-interactive bash invocations that source ~/.bashrc via BASH_ENV to receive exports.
sed -i '/case \$- in/,/esac/d' "$BASHRC" 2>/dev/null || true

# Prefer existing user-local tools when already installed.
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$HOME/.aspire/bin:$HOME/.pwsh:$HOME/.npm-global/bin:$PATH"

# 1. .NET 11 SDK
if ! (command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q "^${DOTNET_CHANNEL}\."); then
  mkdir -p "$HOME/.dotnet"
  curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- \
    --channel "$DOTNET_CHANNEL" \
    --install-dir "$HOME/.dotnet" \
    --no-path
fi

if [ -x "$HOME/.dotnet/dotnet" ] && "$HOME/.dotnet/dotnet" --list-sdks 2>/dev/null | grep -q "^${DOTNET_CHANNEL}\."; then
  export DOTNET_ROOT="$HOME/.dotnet"
  grep -qxF 'export DOTNET_ROOT="$HOME/.dotnet"' "$BASHRC" || echo 'export DOTNET_ROOT="$HOME/.dotnet"' >> "$BASHRC"
fi

PATH_EXPORT='export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$HOME/.aspire/bin:$HOME/.pwsh:$HOME/.npm-global/bin:$PATH"'
grep -qxF "$PATH_EXPORT" "$BASHRC" || echo "$PATH_EXPORT" >> "$BASHRC"

# 2. EF Core CLI (dotnet-ef)
if ! dotnet tool list --global 2>/dev/null | awk 'NR>2 {print tolower($1), $2}' | grep -qx "dotnet-ef ${DOTNET_EF_VERSION}"; then
  dotnet tool update --global dotnet-ef --version "$DOTNET_EF_VERSION"
fi

# 3. Aspire CLI
if ! command -v aspire >/dev/null 2>&1 || ! aspire --version 2>/dev/null | grep -q "^${ASPIRE_VERSION}"; then
  mkdir -p "$HOME/.aspire/bin"
  curl -fsSL https://aspire.dev/install.sh | bash -s -- \
    --version "$ASPIRE_VERSION" \
    --install-path "$HOME/.aspire/bin" \
    --skip-path
fi

# 4. PowerShell (pwsh) standalone tarball (avoids .NET 11 global tool GPO NullReferenceException)
if ! command -v pwsh >/dev/null 2>&1; then
  case "$(uname -m)" in
    x86_64|amd64) PWSH_ARCH="x64" ;;
    aarch64|arm64) PWSH_ARCH="arm64" ;;
    *) PWSH_ARCH="" ;;
  esac
  if [ -n "$PWSH_ARCH" ]; then
    mkdir -p "$HOME/.pwsh"
    tmp_tgz="$(mktemp)"
    trap 'rm -f "$tmp_tgz"' EXIT
    curl -fsSL "https://github.com/PowerShell/PowerShell/releases/download/v${PWSH_VERSION}/powershell-${PWSH_VERSION}-linux-${PWSH_ARCH}.tar.gz" -o "$tmp_tgz"
    tar -xzf "$tmp_tgz" -C "$HOME/.pwsh"
    chmod +x "$HOME/.pwsh/pwsh"
    rm -f "$tmp_tgz"
    trap - EXIT
  fi
fi

# 5. OpenSpec CLI (if npm is available)
if ! command -v openspec >/dev/null 2>&1 && command -v npm >/dev/null 2>&1; then
  npm_prefix="$(npm config get prefix 2>/dev/null || true)"
  if [ -n "$npm_prefix" ] && [ -w "$npm_prefix/lib/node_modules" ]; then
    npm install -g @fission-ai/openspec
  else
    mkdir -p "$HOME/.npm-global"
    NPM_CONFIG_PREFIX="$HOME/.npm-global" npm install -g @fission-ai/openspec
  fi
fi

# 6. Restore NuGet packages for the solution
if [ -f "GitcgNetCord.slnx" ]; then
  dotnet restore GitcgNetCord.slnx
fi
