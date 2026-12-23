# SimpleNotes

App Windows leggera per prendere note in Markdown. Cartelle e note stanno tutte in **un solo file `.md`**, da tenere per esempio su OneDrive.

## Formato del file

```markdown
# Scuola            ← cartella

## Gabriele         ← nota

#mate testo...      ← le etichette si scrivono ovunque

### Verifica        ← titolo dentro la nota (nell'app è "# Verifica")
```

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
| Ctrl+Alt+M | apre SimpleNotes, da qualsiasi programma |
| Ctrl+N / Ctrl+Shift+N | nuova nota / nuova cartella |
| Ctrl+F | cerca in tutte le note |
| / su una riga vuota | menu dei blocchi (tabella, elenco, codice...) |
| Ctrl+B, Ctrl+I, Ctrl+E, Ctrl+H | grassetto, corsivo, codice, evidenziatore (`==testo==`) |
| Ctrl+K | link |
| Ctrl+1…4, Ctrl+0 | titolo, testo normale |
| Ctrl+V, o trascinando un file | inserisce un'immagine (clic destro per la dimensione) |
| `[[` | link a un'altra nota |
| Ctrl+R / Canc nell'elenco | rinomina / elimina |
| Tab, Invio in una tabella | cella a destra, cella sotto (Shift+Invio va a capo) |
| Ctrl+clic su un link | lo apre, anche verso un'altra nota |

La X nasconde la finestra vicino all'orologio; per chiudere davvero: clic destro sull'icona, **Esci**.

I simboli Markdown (`**`, `#`...) si vedono solo sulla riga in cui si scrive.

## Immagini

Stanno nella cartella `immagini` accanto al file delle note: va sincronizzata insieme al file. Togliere un'immagine da una nota non cancella il file. Le immagini dal web non vengono scaricate.

## Sincronizzazione

Prima di ogni salvataggio l'app rilegge il file e unisce le modifiche nota per nota. Se la stessa nota è cambiata su due dispositivi, tiene entrambe le versioni.
Copie di sicurezza (una al giorno, ultime 30) in `%LOCALAPPDATA%\SimpleNotes\backup`.

## Sviluppo

- In VS Code: pannello **Esegui e debug**, scegli **SimpleNotes** e premi la freccia verde. Prima chiudi l'altra copia dell'app (icona → Esci).
- Mentre si sviluppa: **Terminale → Esegui attività → sviluppo**. Aggiorna l'app a ogni salvataggio e usa note di prova in `.dev`; `Ctrl+R` nel terminale la riavvia (serve dopo le modifiche ai `.xaml`).
- `.\pubblica.ps1` crea `dist\SimpleNotes.exe`
- `dotnet run --project tests` esegue i test su formato, unione e salvataggio

Ispirata a [Binderus](https://github.com/binderus/binderus); editor basato su [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) (MIT).
