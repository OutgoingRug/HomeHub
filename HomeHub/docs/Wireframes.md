# HomeHub – wireframy a hlavní obrazovky

Wireframy jsou rovnou implementované jako skutečné stránky aplikace (Razor views).

Screenshoty jsou ve složce `docs/screenshots/`.

## Společný layout

```
+--------------+---------------------------------------------------+
|  [H] HomeHub |  Název stránky                      [Akce] [Akce] |
|              +---------------------------------------------------+
|  PŘEHLED     |                                                   |
|  > Dashboard |                                                   |
|  INFRA       |                obsah stránky                      |
|    Zařízení  |                                                   |
|  3D TISK     |                                                   |
|    Tiskárna  |                                                   |
|    3D modely |                                                   |
|    Filamenty |                                                   |
|  DATA        |                                                   |
|    Soubory   |                                                   |
|  ● Server    |                                                   |
+--------------+---------------------------------------------------+
```

- Tmavé téma (Bootstrap 5 `data-bs-theme="dark"` + vlastní `site.css`).
- Na mobilu se sidebar skryje a otevírá se tlačítkem ☰.
- Ikony jsou inline SVG (`Services/Icons.cs`), žádné CDN, protože server běží v LAN.

## 1. Dashboard (`/`)

```
+----------+ +----------+ +----------+ +----------+
| 6 celkem | | 3 online | | 3 offline| | CPU 15 % |
+----------+ +----------+ +----------+ +----------+
Počítače                         | 3D tiskárna
+-----------+ +-----------+      | +---------------------+
| PC  ●Onl. | | Server    |      | | ( 62 % )  stav      |
| CPU ▓▓░░  | | CPU ▓░░░  |      | | tryska/podložka °C  |
| RAM ▓▓▓░  | | RAM ▓▓░░  |      | +---------------------+
| Disk ▓░░  | | Disk ▓▓▓░ |      | Filamenty
+-----------+ +-----------+      | +---------------------+
                                 | | docházející cívky   |
```

## 2. Zařízení – seznam (`/Devices`)

Filtr (hledání, stav, typ, zobrazit deaktivovaná) a tabulka: název + hostname,
stav, typ, IP, mini bary CPU / RAM / Disk, kdy se agent naposledy ozval, úprava.

## 3. Zařízení – detail (`/Devices/Details/{id}`)

```
+------------------------------------+ +-------------------+
| [OS] Název            ● Online     | | Informace         |
| CPU ▓▓░  RAM ▓▓▓░  Disk ▓▓░        | | hostname, IP, OS, |
+------------------------------------+ | MAC, uptime...    |
+------------------------------------+ +-------------------+
| Historie vytížení (graf CPU / RAM) | | Připojení Agenta  |
|  /\/\__/\/\___/\                   | | API klíč [kopír.] |
| Komponenty (strom CPU, GPU, disky) | | nový klíč, curl   |
+------------------------------------+ +-------------------+
                                       | Deaktivovat/Smazat|
                                       +-------------------+
```

## 4. Zařízení – formulář (`/Devices/Create`, `/Devices/Edit/{id}`)

Název (povinný), typ zařízení, hostname, umístění, IP a MAC adresa (validace,
MAC musí být unikátní), poznámka. U počítače a serveru se po vytvoření rovnou
založí agent a jednorázově se zobrazí jeho API klíč.

## 5. 3D tiskárna (`/Printer`, `/Printer/History`)

Aktuální tisk (náhled, kruhový průběh, soubor, vrstva, čas), teploty
(tryska, podložka, komora + graf), info o tiskárně, poslední tisky.
Historie: tabulka soubor / filament / doba / spotřeba / výsledek / datum.

## 6. 3D modely (`/Models3D`)

Mřížka karet s náhledem, názvem, formáty a tlačítky Stáhnout / Detail.

## 7. Filamenty (`/Filaments`)

Tabulka cívek: barva, výrobce, materiál, zbývající množství (bar + gramy).

## 8. Soubory (`/Files`)

Složky vlevo, upload přetažením a tabulka souborů.
