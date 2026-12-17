# PiProxy

YARP-based reverse proxy that runs on a Raspberry Pi. Flow: **Azure Container App → (Tailscale / Cloudflare Tunnel) → Pi → public web**.

```
Azure Container App ──tunnel──▶ Pi :5000 (PiProxy) ──▶ https://httpbin.org, https://example.com, ...
```

## Layout

| Path                                | Purpose                                                                             |
| ----------------------------------- | ----------------------------------------------------------------------------------- |
| `src/PiProxy/Program.cs`          | Minimal host: YARP, health check, API-key middleware, systemd integration           |
| `src/PiProxy/ApiKeyMiddleware.cs` | Rejects requests without the `X-Proxy-Key` shared secret                          |
| `src/PiProxy/appsettings.json`    | Routes/clusters (`/httpbin/*` → httpbin.org, `/example/*` → example.com)      |
| `deploy/piproxy.service`          | systemd unit (hardened, runs as `piproxy` user)                                   |
| `deploy/install.sh`               | Installs binary + unit + generates API key on the Pi                                |
| `deploy/publish.ps1`              | Publishes `linux-arm64` single-file binary from Windows and `scp`s it to the Pi |

## Run locally

```powershell
$env:ProxyAuth__ApiKey = "dev-key"
dotnet run --project src/PiProxy
# In Windows PowerShell `curl` is an alias for Invoke-WebRequest — use curl.exe
curl.exe http://localhost:5000/healthz
curl.exe -H "X-Proxy-Key: dev-key" http://localhost:5000/httpbin/get
```

## Deploy to the Pi

```powershell
.\deploy\publish.ps1 -PiHost pi@raspberrypi.local        # 64-bit OS
.\deploy\publish.ps1 -PiHost pi@raspberrypi.local -Rid linux-arm   # 32-bit OS
```

Then on the Pi:

```bash
cd ~/piproxy && chmod +x deploy/install.sh && sudo ./deploy/install.sh ./publish
sudo cat /etc/piproxy/piproxy.env   # copy the generated ProxyAuth__ApiKey into the Azure Container App secret
```

## Adding a target

Add a route + cluster pair under `ReverseProxy` in `appsettings.json`. Keep the `RequestHeaderRemove: X-Proxy-Key` transform so the secret is never forwarded upstream, and `X-Forwarded: Off` + `RequestHeaderRemove: Forwarded` so the upstream never learns the original caller's IP/host. Response-side scrubbing (`Server`, `X-Powered-By`, `x-ms-*`, `X-Azure-*`, ARRAffinity cookies, etc.) is applied globally in `Program.cs` via `UpstreamFingerprintHeaders`, so callers cannot tell what platform hosts the upstream. `Location` headers on redirects are rewritten too (`LocationRewriter`): absolute URLs pointing at the cluster's destination host or any `*.azurecontainerapps.io` / `*.azurewebsites.net` / `*.azurefd.net` host become `<scheme>://<pi-host>/<route-prefix>/...`, and root-relative redirects get the route prefix re-attached.

## Exposing the Pi to Azure

- **Tailscale**: install on the Pi and in the Container App (sidecar or `tailscale` userspace), call `http://<pi-tailscale-ip>:5000`.
- **Cloudflare Tunnel**: `cloudflared tunnel --url http://localhost:5000`; Azure calls the public hostname. Put a Cloudflare Access policy in front in addition to the API key.
