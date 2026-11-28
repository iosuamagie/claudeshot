# claudeshot

Unealtă de screenshot pentru Windows, în stilul Lightshot:

1. apeși **PrtSc**;
2. tragi un dreptunghi cu mouse-ul (Esc sau click dreapta = anulezi);
3. poza se salvează în `D:\Claude-Projects\claude-screenshots\`;
4. calea fișierului ajunge în clipboard, iar cu Ctrl+V o lipești în Claude Code, care atașează imaginea.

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
