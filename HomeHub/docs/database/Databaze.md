# Databáze HomeHub

SQL Server · Entity Framework Core · Code First

Struktura databáze je definovaná v kódu:

| Co | Kde |
|---|---|
| Entity (třídy tabulek) | `Models/Devices`, `Models/Metrics`, `Models/Monitoring`, `Models/Printing` |
| DbContext | `Data/HomeHubDbContext.cs` |
| Konfigurace tabulek (délky, indexy, vazby) | `Data/Configurations/*.cs` |
| Výchozí metriky (seed) | `Models/Metrics/MetricKeys.cs` |
| Migrace | `Data/Migrations` |
| Connection string | `appsettings.json` → `ConnectionStrings:HomeHub` |

## Vytvoření databáze

Příkazy se spouští v terminálu ve složce projektu (tam, kde je `HomeHub.csproj`).

1. Jednorázově nainstalovat nástroj EF Core:

   ```
   dotnet tool install --global dotnet-ef
   ```

2. Vytvořit první migraci (jen jednou, výsledek se commitne do projektu):

   ```
   dotnet ef migrations add InitialCreate --output-dir Data/Migrations
   ```

3. Vytvořit databázi – **jedna z variant**:

   **A) Přes SSMS**

   ```
   dotnet ef migrations script --idempotent --output docs/database/HomeHub.sql
   ```

   V SSMS 22:
   1. Otevřít a spustit `docs/database/00_CreateDatabase.sql` (vytvoří prázdnou databázi `HomeHub`).
   2. Otevřít `docs/database/HomeHub.sql`, v rozbalovacím seznamu databází nahoře vybrat **HomeHub** a spustit (F5).

   **B) Přímo z příkazové řádky**

   ```
   dotnet ef database update
   ```

   Vytvoří databázi i tabulky podle connection stringu v `appsettings.json`.

Skript z varianty A je idempotentní – jde ho spustit opakovaně, provede jen migrace, které v databázi ještě nejsou.

### Connection string

Výchozí hodnota v `appsettings.json`:

```
Server=localhost;Database=HomeHub;Trusted_Connection=True;TrustServerCertificate=True
```

`Server` musí odpovídat názvu serveru z přihlašovacího okna SSMS, např. `localhost`,
`.\SQLEXPRESS` nebo `(localdb)\MSSQLLocalDB`. Pro přihlášení jménem a heslem místo
`Trusted_Connection=True` použij `User Id=...;Password=...`.

## Změny struktury

Při každé změně entit nebo konfigurace:

```
dotnet ef migrations add NazevZmeny --output-dir Data/Migrations
dotnet ef migrations script --idempotent --output docs/database/HomeHub.sql
```

a skript spustit v SSMS (nebo `dotnet ef database update`).

## Tabulky

```mermaid
erDiagram
    Devices ||--o| Agents : has
    Devices ||--o{ DeviceChecks : monitored_by
    Devices ||--o{ DeviceComponents : contains
    DeviceComponents o|--o{ DeviceComponents : parent_of
    DeviceComponents ||--o{ DeviceMetricSamples : reports
    MetricDefinitions ||--o{ DeviceMetricSamples : defines
    Agents o|--o{ DeviceMetricSamples : collects
    Devices ||--o{ Services : hosts
    Services ||--o{ ServiceChecks : monitored_by
    Devices ||--o| Printers : specializes
    Printers ||--o{ PrintJobs : contains
    PrintJobs o|--o{ DeviceMetricSamples : relates_to
```

| Tabulka | Obsah |
|---|---|
| Devices | Zařízení v síti (počítač, server, router, NAS, tiskárna, jiné) |
| Agents | Agent na zařízení (max. 1 na zařízení), hash API klíče, poslední heartbeat |
| DeviceChecks | Historie kontrol dostupnosti zařízení |
| DeviceComponents | Hardwarové komponenty ve stromu (System → CPU, GPU → senzor…) |
| MetricDefinitions | Definice metrik (`cpu.usage`, `gpu.temperature`…) |
| DeviceMetricSamples | Naměřené hodnoty všech metrik (časová řada) |
| Services | Služby na zařízeních, jejichž dostupnost se kontroluje (HTTP/TCP) |
| ServiceChecks | Historie kontrol služeb |
| Printers | Údaje specifické pro 3D tiskárnu (1:1 s Devices) |
| PrintJobs | Tiskové úlohy |

### Doplnění oproti původnímu návrhu 1.0

| Změna | Důvod |
|---|---|
| `Agents.ApiKeyHash` char(64), NOT NULL, UNIQUE | Autentizace agenta. Ukládá se jen SHA-256 hash klíče, ne klíč samotný. |
| `Agents.Version`, `OperatingSystem`, `Architecture` jsou NULL | Agent se vytvoří ve webu při vygenerování klíče, tyto údaje doplní až při prvním heartbeatu. |
| Unikátní index `DeviceComponents (DeviceId, Identifier)` | Agent posílá komponenty podle identifikátoru, server je podle něj páruje. |
| Metriky `memory.total`, `disk.used`, `disk.total`, `gpu.vram.total`, `system.uptime` | Bez celkové kapacity nejde spočítat procenta využití RAM a disků. |
| Hodnoty enumů začínají od 1 | Hodnota 0 tak nikdy neznamená platný typ omylem (neinicializovaná hodnota). |
| Check constraint `CK_Services_CheckIntervalSeconds` | Interval kontroly musí být kladný. |

### Pravidla

- Časy jsou v UTC (`datetime2`), sloupce končí na `AtUtc`.
- Enumy jsou `tinyint`.
- Časové řady (`DeviceChecks`, `DeviceMetricSamples`, `ServiceChecks`, `PrintJobs`, `DeviceComponents`) mají `bigint` klíče.
- `DeviceMetricSamples`: vyplněný je právě jeden ze sloupců `NumericValue` / `BooleanValue` / `TextValue`
  (check constraint `CK_DeviceMetricSamples_SingleValue`); aplikace navíc kontroluje, že odpovídá `ValueType` metriky.
- Komponenta, ke které agent posílá hodnotu, musí patřit zařízení tohoto agenta (aplikace páruje komponenty jen v rámci zařízení).
- Zařízení se běžně nemaže, ale deaktivuje (`IsEnabled = 0`). Trvalé smazání v aplikaci odstraní i celou historii.
- Kaskádové mazání vede k `DeviceMetricSamples` jen jednou cestou (`Devices → DeviceComponents → DeviceMetricSamples`),
  ostatní vazby jsou `NO ACTION` – SQL Server víc kaskádových cest ke stejné tabulce nepovolí.
