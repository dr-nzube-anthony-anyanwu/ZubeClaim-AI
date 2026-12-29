# Local setup: Ubuntu on WSL 2

Run these yourself: `sudo` asks for your Ubuntu password, which should never be shared with Claude. Run one block at a time and stop if anything fails. These versions were installed and verified on 28 December 2026.

Open Ubuntu from the Start menu ("Ubuntu 22.04"), or run `wsl -d Ubuntu-22.04` in PowerShell.

## 1. System packages (administrator)
```bash
sudo apt-get update
sudo apt-get upgrade
sudo apt-get install -y ca-certificates curl git unzip xz-utils build-essential python3-venv
```

## 2. .NET 10 SDK (administrator)
Uses the Ubuntu .NET backports source named in Microsoft's instructions. Version found: 10.0.116.
```bash
sudo add-apt-repository ppa:dotnet/backports
sudo apt-get update
sudo apt-get install -y dotnet-sdk-10.0
dotnet --info
```

If another tool, such as dotnetup, installed a second .NET, nothing needs to change: `global.json` tells every .NET 10 command where this project's version is.

## 3. Node.js 24 LTS (last line needs administrator)
`sha256sum` must print `OK`; otherwise nothing is installed.
```bash
cd "$(mktemp -d)"
curl -fsSLO https://nodejs.org/dist/v24.24.0/node-v24.24.0-linux-x64.tar.xz
echo "e18f625c59096773a08eabc889e41a9b44a265478ca3ad36441b66f8216dde17  node-v24.24.0-linux-x64.tar.xz" | sha256sum -c - \
  && sudo tar -C /usr/local --strip-components=1 --no-same-owner -xJf node-v24.24.0-linux-x64.tar.xz
hash -r; which node npm; node --version; npm --version
```
Both paths should start with `/usr/local/bin`, not `/mnt/c`.

## 4. Gitleaks 8.30.1 (last line needs administrator)
```bash
cd "$(mktemp -d)"
curl -fsSLO https://github.com/gitleaks/gitleaks/releases/download/v8.30.1/gitleaks_8.30.1_linux_x64.tar.gz
echo "551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb  gitleaks_8.30.1_linux_x64.tar.gz" | sha256sum -c - \
  && tar -xzf gitleaks_8.30.1_linux_x64.tar.gz gitleaks && sudo install -m 0755 gitleaks /usr/local/bin/gitleaks
gitleaks version
```

## 5. Git identity (no administrator)
Your GitHub no-reply address keeps your personal email out of commits.
```bash
git config --global user.name "YOUR NAME"
git config --global init.defaultBranch main
```
Then, inside the repository, set the no-reply address and turn on the commit check:
```bash
cd ~/projects/ZubeClaim-AI
git config --local user.email "ID+USERNAME@users.noreply.github.com"
git config --local core.hooksPath scripts/git-hooks
```

## 6. Docker Desktop integration (in Windows)
1. In Docker Desktop, open **Settings > Resources > WSL Integration**.
2. Turn on **Ubuntu-22.04** and select **Apply**.
3. In a new Ubuntu window, run `docker version`.

Do not install Docker Engine inside Ubuntu, and do not use Docker's clean-up, prune or reset options.

## 7. VS Code and Claude Code
Claude Code, using Anthropic's installer (no administrator):
```bash
curl -fsSL https://claude.ai/install.sh | bash
```
Open a new Ubuntu window, then:
```bash
cd ~/projects/ZubeClaim-AI
claude --version
code .
```
The VS Code window should show **WSL: Ubuntu-22.04** at the bottom left. In Extensions, install **Claude Code** (Anthropic) and **C#** (`ms-dotnettools.csharp`) in WSL. C# Dev Kit is optional and has its own licence terms.

ZubeClaim does not need cloud credentials: do not run `aws` or `az` for this project or let any tool read cloud credential folders.

## 8. Final checks
```bash
cd ~/projects/ZubeClaim-AI
dotnet --info; node --version; npm --version; python3 --version; git --version
gitleaks version; docker version; claude --version
gitleaks dir --redact .
df -h /mnt/c

# Temporary build test, outside the project
T=$(mktemp -d) && dotnet new console -o "$T/hello" && dotnet run --project "$T/hello"
```
The last command should print `Hello, World!`. Then ask Claude to rerun and record the Phase 00 checks.

## Local HTTPS
Run `scripts/setup-local-https.sh` once. It creates a certificate that is valid only for `localhost` and prints a command for Windows PowerShell. Windows asks you to confirm; choose **Yes**. Without this step the browser shows a warning.

The script also prints a command that removes the trust later. Use exactly that command: it names this one certificate by its fingerprint. Never remove by the name `localhost`, because other projects may use certificates with the same name. The certificate lasts one year; run the script again to renew it.

## Virus scanner
Uploaded documents stay locked until they are scanned. Start the scanner when you need it with `scripts/scanner.sh start`, and stop it with `scripts/scanner.sh stop`. The first start downloads its virus list. It uses about 1 GB of memory while running.

## Document reading service
Start it when you need it with `scripts/ai-service.sh start`, and stop it with `scripts/ai-service.sh stop`. The first start builds it, which downloads about 200 MB and can take several minutes. `scripts/ai-service.sh demo-documents` writes pretend bills to upload into `~/.config/zubeclaim-ai/demo-documents`.

## Language model
Optional. Everything works without it.

1. On openrouter.ai, create a separate key for ZubeClaim with its own small credit limit.
2. In Ubuntu, store it in the private folder. The key stays invisible while you paste it:
```bash
(umask 077; read -rsp "Paste the key, then press Enter: " k; printf %s "$k" > ~/.config/zubeclaim-ai/openrouter.key; echo; echo Saved)
```
3. `scripts/assistants.sh status` shows whether the key is there. It never shows the key.
4. `scripts/assistants.sh show` prints exactly what would be sent. `scripts/assistants.sh on` switches it on after asking you, `off` switches it off.

Never put the key into `.env`, a settings file, a chat or an email. If it was ever visible somewhere, delete it on openrouter.ai and create a new one.

## Test browser
`scripts/setup-browser-tests.sh` downloads the browser used by the automatic tests. It needs no administrator rights: missing system libraries go into `~/.cache/zubeclaim-browser-libs`, only for this browser.

## Ports
All services listen on `127.0.0.1` only (ADR-014).

| Service | Port | Set in | Can be overridden with |
|---|---|---|---|
| Website (Next.js) | 3071 | `frontend/package.json` | None |
| API (ASP.NET Core) | 8071 | `appsettings.json`, `launchSettings.json` | `Kestrel__Endpoints__LocalHttp__Url` |
| Address the website uses for the API | 8071 | `frontend/lib/api-status.ts` | `ZUBECLAIM_API_URL` |
| Document reading service, only when started | 8072 | `config/local-ports.env`, `appsettings.json` | `Intelligence__Url` |
| Virus scanner, only when started | 8073 | `config/local-ports.env`, `appsettings.json` | `Scanner__Port` |
| PostgreSQL | 5433 | `config/local-ports.env` | None |

To change a port, edit `config/local-ports.env`, then run the tests. They name every file that still differs.
