# PlainLeaf

App Windows leggera per prendere note in Markdown. Cartelle e note stanno tutte in **un solo file `.md`**, da tenere per esempio su OneDrive.

## Installazione

- **Dal Microsoft Store**: **PlainLeaf – Markdown Notes** (in preparazione). Si aggiorna da sola.
- **Senza Store**, dalle [release](https://github.com/giongy/PlainLeaf/releases/latest); basta un file:
  - **`PlainLeaf.exe`** (2 MB): per PC con il [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Se manca, all'avvio l'app avvisa e propone il download.
  - **`PlainLeaf-completo.zip`** (68 MB): .NET incluso, per qualsiasi PC Windows a 64 bit. Estrai `PlainLeaf.exe` e aprilo.

Metti l'exe in una cartella definitiva prima di attivare "Avvia con Windows".

Chi usava l'app quando si chiamava SimpleNotes ritrova impostazioni e note: al primo avvio PlainLeaf le riprende da lì.

## Formato del file

```markdown
# Scuola            ← cartella

## Gabriele         ← nota

#mate testo...      ← le etichette si scrivono ovunque

### Verifica        ← titolo dentro la nota (nell'app è "# Verifica")

# Scuola/Lingue   ← sottocartella di Scuola (un livello solo)

## Inglese         ← nota nella sottocartella
```

Preferiti, archivio e cestino stanno nello stesso file, così arrivano anche sugli altri dispositivi:

| Nel file | Nell'app |
| --- | --- |
| `## Spesa ★` | nota tra i **Preferiti** |
| `# Archivio/Casa` | note archiviate che erano in Casa |
| `# Cestino/Casa` | note eliminate da Casa: restano nel file finché non svuoti il cestino (clic destro su **Cestino**) |

Il file è Markdown standard (CommonMark, più tabelle, caselle e barrato di GitHub), leggibile con qualsiasi viewer. Le abbreviazioni dell'app vengono tradotte quando salva:

| Nell'app | Nel file |
| --- | --- |
| `[[Lista spesa]]` | `[Lista spesa](#lista-spesa)`, link cliccabile nei viewer |
| `==testo==` | `<mark>testo</mark>` |
| a capo semplice | due spazi a fine riga, così il viewer non unisce le righe |

## Uso

| Tasto | Cosa fa |
| --- | --- |
| Ctrl+Alt+N | nota rapida, da qualsiasi programma |
| Ctrl+Alt+M | apre PlainLeaf, da qualsiasi programma |
| Ctrl+N / Ctrl+Shift+N | nuova nota / nuova cartella |
| Ctrl+F | cerca in tutte le note |
| Ctrl+O, o il nome del file in basso a sinistra | apre, crea o cambia file di note |
| / su una riga vuota | menu dei blocchi (tabella, elenco, codice...) |
| Ctrl+B, Ctrl+I, Ctrl+E, Ctrl+H | grassetto, corsivo, codice (un blocco, se selezioni più righe), evidenziatore (`==testo==`) |
| Ctrl+K | link |
| Ctrl+1…4, Ctrl+0 | titolo, testo normale |
| Ctrl+V, o trascinando un file | inserisce un'immagine (clic destro per la dimensione) |
| `[[` | link a un'altra nota |
| Ctrl+R / Canc nell'elenco | rinomina / elimina |
| trascinare una cartella | su un'altra: diventa sua sottocartella; sul bordo alto: si sposta prima di quella |
| Tab, Invio in una tabella | cella a destra, cella sotto (Shift+Invio va a capo) |
| Ctrl+clic su un link | lo apre, anche verso un'altra nota |
| ? in basso a destra | guida rapida |

La nota rapida propone la cartella scelta in **Impostazioni → Cartella delle note rapide**; si può cambiare per la singola nota.

Lingue: italiano, inglese, francese e spagnolo. L'app segue quella di Windows; si cambia in **Impostazioni → Lingua**.

La X chiude l'app. Per avere le scorciatoie sempre pronte, attiva **Impostazioni → Quando chiudo la finestra, resta attivo vicino all'orologio**: allora la X nasconde soltanto, e per chiudere davvero c'è **Esci** nel clic destro sull'icona.

I simboli di grassetto, corsivo, barrato, codice, evidenziato e titoli sono sempre nascosti. Quelli di link, caselle e linee divisorie si vedono solo sulla riga in cui si scrive. Per vederli tutti: **Vista → Markdown**.

## Immagini

Stanno nella cartella `immagini` accanto al file delle note: va sincronizzata insieme al file. Togliere un'immagine da una nota non cancella il file. Le immagini dal web non vengono scaricate.

## Sincronizzazione

Prima di ogni salvataggio l'app rilegge il file e unisce le modifiche nota per nota. Se la stessa nota è cambiata su due dispositivi, tiene entrambe le versioni.
Copie di sicurezza (una al giorno per ogni file di note, ultime 30) in `%LOCALAPPDATA%\PlainLeaf\backup`; con la versione dello Store, in `%LOCALAPPDATA%\Packages\lsgag.PlainLeaf…\LocalState\backup`.

## Sviluppo

- In VS Code: pannello **Esegui e debug**, scegli **PlainLeaf** e premi la freccia verde. Prima chiudi l'altra copia dell'app (icona → Esci).
- Mentre si sviluppa: **Terminale → Esegui attività → sviluppo**. Aggiorna l'app a ogni salvataggio e usa note di prova in `.dev`; `Ctrl+R` nel terminale la riavvia (serve dopo le modifiche ai `.xaml`).
- Creare l'exe: `Ctrl+Shift+B` in VS Code, poi scegli piccola, completa o entrambe. Da terminale: `.\pubblica.ps1`
- `dotnet run --project tests` esegue i test su formato, unione e salvataggio
- I testi dell'interfaccia stanno in `src/Strings.cs`, nelle quattro lingue: i test segnalano quelli non tradotti
- Microsoft Store: `packaging\pack.ps1` crea il pacchetto, `store\make-listing.ps1` la scheda; tutti i passi in [store/README.md](store/README.md)

I dati restano sul PC: [informativa sulla privacy](PRIVACY.md).

Licenza [MIT](LICENSE).

Ispirata a [Binderus](https://github.com/binderus/binderus); editor basato su [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) (MIT).
