# HomeHub Agent

Malá konzolová aplikace (.NET 10), která běží na sledovaném počítači a každých 15 sekund posílá
jeho stav na server HomeHub (`POST /api/agent/heartbeat`).

Podporované systémy: **Windows**, **Linux** (x64 i ARM, třeba Raspberry Pi), **macOS** (Intel i Apple Silicon).

## Co agent posílá

| Metrika | Komponenta | Windows | Linux | macOS |
|---|---|:-:|:-:|:-:|
| `cpu.usage` – využití CPU (%) | system | ✅ | ✅ | ✅ |
| `cpu.temperature` – teplota CPU (°C) | `cpu0` | – | ✅ | – |
| `memory.used`, `memory.total` (B) | system | ✅ | ✅ | ✅ |
| `gpu.usage`, `gpu.temperature`, `gpu.vram.used`, `gpu.power` | `gpu0`… | NVIDIA | NVIDIA | – |
| `gpu.vram.total` (B) | `gpu0`… | ✅ | NVIDIA | – |
| `disk.used`, `disk.total` (B) | `disk-c`, `disk-root`… | ✅ | ✅ | ✅ |
| `network.receive.rate`, `network.transmit.rate` (B/s) | `net-…` | ✅ | ✅ | ✅ |
| `system.uptime` (s) | system | ✅ | ✅ | ✅ |

Kromě metrik posílá název OS, architekturu, hostname, IP adresu a seznam komponent (model počítače /
základní deska, procesor, grafické karty, disky, síťové adaptéry). Síťové adaptéry jen skutečné –
s MAC i IP adresou, bez VPN, virtuálních adaptérů a systémových filtrů. Komponenty jen při startu, po obnovení spojení, když se něco změní a jednou za hodinu.

Odkud se data berou:

- **Windows** – WinAPI (`GetSystemTimes`, `GlobalMemoryStatusEx`) a registr (název CPU a Windows).
- **Linux** – soubory `/proc/stat`, `/proc/meminfo`, `/proc/cpuinfo`, `/etc/os-release`, `/sys/class/hwmon`.
- **macOS** – `host_statistics`, `sysctl` a příkaz `vm_stat`.
- **Všude** – disky přes `DriveInfo`, síť přes `NetworkInterface`.
- **NVIDIA grafiky** – nástroj `nvidia-smi` (instaluje se s ovladačem). Na notebooku ho jde vypnout
  přes `"ReadNvidiaGpu": false`, pokud by budil dedikovanou grafiku a zvyšoval spotřebu.

## Spojení se serverem a výpadky

1. Po startu agent zavolá `GET /api/agent/ping` – ověří adresu serveru a API klíč.
2. Pak posílá heartbeat. Interval určuje server (`DeviceMonitoring:HeartbeatIntervalSeconds`).
3. Když server neodpovídá, agent to zkouší znovu s rostoucí pauzou **5 s → 10 s → 20 s → … → max. 5 min**.
4. Po 3 neúspěšných pokusech za sebou prohledá místní síť. Když HomeHub najde na jiné adrese
   (server dostal novou IP nebo se přestěhoval na jiný počítač) **a ten server přijme jeho klíč**,
   uloží si novou adresu do `appsettings.Local.json` a připojí se tam. Jiný HomeHub v síti
   (třeba vývojová verze v Rideru) agenta „neukradne“.
5. Po obnovení spojení znovu pošle ping a seznam komponent.
6. Neplatný klíč (401) – zařízení bylo smazané, dostalo nový klíč nebo je nová databáze → po 3 pokusech
   agent sám požádá o novou registraci. Na stránce Zařízení ji pak připojíš k **existujícímu** zařízení
   (historie zůstane), nebo schválíš jako nové. Deaktivované zařízení (403) → zkouší každých 5 minut.
   Stejný klíč na dvou počítačích (423) → server přijímá data jen od počítače, který se hlásil naposledy.
7. Konfigurace se načítá za běhu – po opravě klíče nebo adresy není potřeba agenta restartovat.
8. Když agent spadne, služba Windows / systemd / launchd ho spustí znovu.

## Připojení nového počítače

1. Zkopíruj agenta na počítač (složka z `dotnet publish`, viz níže).
2. Spusť ho v terminálu: `./HomeHub.Agent` (Windows: `HomeHub.Agent.exe`).
3. Agent sám najde HomeHub v síti (UDP broadcast na port **5225**) a zaregistruje se.
4. V HomeHubu na stránce **Zařízení** se objeví „Nové počítače čekají na schválení“ → **Schválit**.
5. Agent si vyzvedne API klíč, uloží ho do `appsettings.Local.json` a zeptá se,
   jestli se má nainstalovat jako služba (Windows si řekne o oprávnění správce, Linux/macOS přes `sudo`).

Když server v síti nenajde (jiná podsíť, firewall), zeptá se na adresu ručně. Když jich najde víc
(ostrý server + vývojová verze), nechá tě vybrat.

Agent nainstalovaný jako služba bez klíče (nebo po smazání zařízení) se zaregistruje sám – stačí ho
schválit na stránce Zařízení.

### Příkazy

| Příkaz | Co dělá |
|---|---|
| `HomeHub.Agent` | běh agenta; bez klíče v terminálu spustí průvodce připojením |
| `HomeHub.Agent setup` | znovu projít průvodce (jiný server, nový klíč) |
| `HomeHub.Agent install` | nainstalovat jako službu (správce / `sudo`) |
| `HomeHub.Agent uninstall` | odinstalovat službu |

Služba se instaluje do `C:\Program Files\HomeHub Agent` (Windows, služba `HomeHubAgent`),
`/opt/homehub-agent` (Linux, systemd `homehub-agent`) nebo `/usr/local/homehub-agent`
(macOS, launchd `com.homehub.agent`, log `/var/log/homehub-agent.log`).

### Co musí být povolené na serveru

Ve Windows Firewallu na počítači se serverem (síť musí být **soukromá**):

```powershell
New-NetFirewallRule -DisplayName "HomeHub 5224" -Direction Inbound -Protocol TCP -LocalPort 5224 -Action Allow -Profile Private
New-NetFirewallRule -DisplayName "HomeHub discovery" -Direction Inbound -Protocol UDP -LocalPort 5225 -Action Allow -Profile Private
```

Server musí běžet s profilem **lan** (poslouchá na `0.0.0.0:5224`).

## Nastavení

`appsettings.json` (je v gitu, bez klíče):

```json
"Agent": {
  "ServerUrl": "",
  "ApiKey": "",
  "IntervalSeconds": 15,
  "ComponentsRefreshMinutes": 60,
  "ReadNvidiaGpu": true,
  "RequestTimeoutSeconds": 10,
  "MaxRetryDelaySeconds": 300
}
```

Prázdný `ServerUrl` = najít server v síti. Adresu serveru a klíč zapisuje průvodce do
**`appsettings.Local.json`** (soubor je v `.gitignore`). Ručně to jde takhle:

```json
{
  "Agent": {
    "ServerUrl": "http://192.168.1.10:5224",
    "ApiKey": "klíč ze stránky zařízení"
  }
}
```

## Spuštění při vývoji (Rider)

1. Vytvoř `HomeHub.Agent/appsettings.Local.json` s klíčem (viz výše).
2. Spusť server HomeHub (profil `http`).
3. Spusť konfiguraci **HomeHub.Agent**. Oba projekty najednou: *Run → Edit Configurations → + → Compound*.

## Publikování

Výsledek je jeden spustitelný soubor, na cílovém počítači není potřeba instalovat .NET:

```bash
dotnet publish HomeHub.Agent -c Release -r win-x64     --self-contained -p:PublishSingleFile=true -o publish/win-x64
dotnet publish HomeHub.Agent -c Release -r linux-x64   --self-contained -p:PublishSingleFile=true -o publish/linux-x64
dotnet publish HomeHub.Agent -c Release -r linux-arm64 --self-contained -p:PublishSingleFile=true -o publish/linux-arm64
dotnet publish HomeHub.Agent -c Release -r osx-arm64   --self-contained -p:PublishSingleFile=true -o publish/osx-arm64
```

Na macOS je program sestavený na Windows nepodepsaný – před prvním spuštěním:

```bash
chmod +x HomeHub.Agent
xattr -d com.apple.quarantine HomeHub.Agent 2>/dev/null
codesign --force --sign - HomeHub.Agent
```

## Ruční instalace služby

Normálně stačí `HomeHub.Agent install`. Pro ruční instalaci jsou ve složce `install/` připravené soubory
(`install-windows.ps1`, `homehub-agent.service`, `com.homehub.agent.plist`), postup je v jejich hlavičce.

## Server dostupný z jiných počítačů

Profil `http` v Rideru poslouchá jen na `localhost`. Pro ostatní počítače spusť server s profilem **lan**
a povol porty ve firewallu (viz „Co musí být povolené na serveru“).
