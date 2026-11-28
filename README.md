# claudeshot

Unealtă de screenshot pentru Windows, în stilul Lightshot:

1. apeși **PrtSc**;
2. tragi un dreptunghi cu mouse-ul; îl poți ajusta trăgând de colțuri și margini sau îl muți trăgând din interior (deasupra vezi mărimea, de exemplu „812 × 430”);
   - apeși **PrtSc încă o dată** (sau Ctrl+A) și se selectează tot ecranul pe care e mouse-ul;
3. alegi un buton din bara de sub selecție:

| Buton | Tastă | Ce face |
|---|---|---|
| 🔗 Copiază calea | Enter | salvează în `D:\Claude-Projects\claude-screenshots\` și copiază calea (Ctrl+V în Claude Code atașează poza) |
| 🖼 Copiază imaginea | Ctrl+C | salvează și copiază imaginea (Ctrl+V în WhatsApp, Word etc.) |
| 💾 Salvează ca… | Ctrl+S | alegi tu unde se salvează; calea ajunge în clipboard |
| 📌 Pin | - | poza rămâne lipită pe ecran (o muți trăgând de ea; dublu-click sau Esc o închide; click dreapta = meniu) |
| ✕ Anulează | Esc / click dreapta | iese fără să salveze |

Iconița se desenează cu `make-icon.ps1`, din harta de pixeli din script.

Stă lângă ceas (tray). Meniul are: „Fă un screenshot”, „Deschide folderul” și „Ieșire”.

## Instalare

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Scriptul compilează `claudeshot.exe` cu `csc.exe` din Windows (.NET Framework 4, nu instalezi nimic), pune o scurtătură în folderul de Startup și pornește aplicația.

Lightshot trebuie închis și scos de la startup, altfel ocupă tasta PrtSc.

## Test

```powershell
(Start-Process .\claudeshot.exe --selftest -Wait -PassThru).ExitCode   # 0 = OK
```

## Dezinstalare

Alegi „Ieșire” din meniu și ștergi `claudeshot.lnk` din `shell:startup`.
