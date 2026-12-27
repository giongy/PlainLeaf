# PlainLeaf

App Windows leggera per prendere note in Markdown. Cartelle e note stanno tutte in **un solo file `.md`**, da tenere per esempio su OneDrive.

## Installazione

- **Dal Microsoft Store**: **PlainLeaf – Markdown Notes**. Si aggiorna da sola.
- **Senza Store**, dalle [release](https://github.com/giongy/PlainLeaf/releases/latest); basta un file:
  - **`PlainLeaf.exe`** (3 MB): per PC con il [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Se manca, all'avvio l'app avvisa e propone il download.
  - **`PlainLeaf-completo.zip`** (69 MB): .NET incluso, per qualsiasi PC Windows a 64 bit. Estrai `PlainLeaf.exe` e aprilo.

Metti l'exe in una cartella definitiva prima di attivare "Avvia con Windows".

## Formato del file

Un file nuovo comincia con la nota **Guida a PlainLeaf**, col lucchetto, che mostra le funzioni usandole, e una nota vuota per scrivere. La guida è nella lingua dell'app.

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
| Ctrl+F | cerca nelle note di tutti i file delle linguette; un risultato di un altro file lo apre, e la ricerca resta |
| clic su un'etichetta a sinistra | filtra le note; con più etichette scelte, quelle che ne hanno almeno una. Per averle tutte: cerca `#una #altra` |
| Ctrl+O, o + in basso a sinistra | apre o crea un file di note |
| / su una riga vuota | menu dei blocchi (tabella, elenco, codice...) |
| Ctrl+B, Ctrl+I, Ctrl+E, Ctrl+H | grassetto, corsivo, codice (un blocco, se selezioni più righe), evidenziatore (`==testo==`), nell'ultimo colore scelto |
| Ctrl+P | stampa la nota aperta |
| Ctrl+K | link: chiede il testo e l'indirizzo. Su un link lo cambia, come il clic destro → **Modifica link…** |
| Ctrl+1…4, Ctrl+0 | titolo, testo normale |
| Ctrl+V | incolla. Da Word, Excel, pagine web ed email restano titoli, elenchi, caselle, tabelle, link e grassetto |
| Ctrl+Shift+V | incolla solo il testo |
| Ctrl+V su un'immagine copiata, o trascinando un file | inserisce un'immagine (clic destro per la dimensione) |
| `[[` | link a un'altra nota, come il pulsante della barra o Ctrl+Shift+K; un clic lo apre |
| Ctrl+R / Canc nell'elenco | rinomina / elimina |
| trascinare una cartella | su un'altra: diventa sua sottocartella; sul bordo alto: si sposta prima di quella |
| linguette a sinistra | un file ciascuna: un clic lo apre, trascinandole si cambia l'ordine. Clic destro: rinomina il file, lo copia altrove con le immagini, lo mostra nella cartella o lo toglie dall'elenco, senza cancellarlo. ☰ le allarga. In una finestra molto stretta al loro posto c'è un pulsante in basso, con gli stessi comandi |
| trascinare una nota o una cartella su una linguetta | la sposta in quel file, nella cartella con lo stesso nome (creata se manca), con le sue immagini. Per scegliere la cartella: clic destro, **Sposta in → Altro file**. I collegamenti tra note valgono solo dentro lo stesso file |
| ‹ sopra le cartelle | le riduce a una colonna stretta |
| Tab, Invio in una tabella | cella a destra, cella sotto (Shift+Invio va a capo) |
| Tab / Shift+Tab in un elenco o in una citazione | un livello più dentro / più fuori |
| trascinare sulle celle, o Ctrl+A due volte | sceglie più celle: formati, colori, copia, taglia e Canc valgono per tutte |
| pulsanti sotto una tabella | righe, colonne, allineamento della colonna |
| etichetta in alto in un blocco di codice | sceglie il linguaggio per i colori; accanto, copia il codice |
| Ctrl+clic su un link | lo apre, anche verso un'altra nota |
| ? in basso a destra | apre la nota **Guida a PlainLeaf**; se è stata eliminata, la ricrea |

La nota rapida va nel file e nella cartella scelti in **Impostazioni → Scorciatoie e nota rapida**, qualunque file sia aperto; la cartella si può cambiare per la singola nota.

Lingue: italiano, inglese, francese e spagnolo. L'app segue quella di Windows; si cambia in **Impostazioni → Lingua**.

La X chiude l'app. Per avere le scorciatoie sempre pronte, attiva **Impostazioni → Quando chiudo la finestra, resta attivo vicino all'orologio**: allora la X nasconde soltanto, e per chiudere davvero c'è **Esci** nel clic destro sull'icona.

**Stella e lucchetto**: accanto al titolo. La stella mette la nota tra i preferiti; il lucchetto la blocca (anche dal clic destro sulla nota). Il clic destro nel testo lo ricorda in cima al menu. Si legge, si copia e si seguono i link, ma per modificarla bisogna togliere il lucchetto e confermare. Nel file è un 🔒 dopo il titolo.

I simboli del Markdown sono sempre nascosti, e si scrive come in un programma di videoscrittura: una frase in grassetto spezzata con Invio resta in grassetto su tutte e due le righe, un link anche; cancellando o incollando a metà di un formato non restano simboli in giro. Per vederli e scriverli a mano: interruttore **Markdown** in alto. Chi scrive `**così**`, `- ` o `# ` anche nella vista formattata ottiene il formato.

## Incollare da altri programmi

Si converte solo ciò che nell'originale è già titolo, elenco o tabella; nel testo semplice si riconoscono pallini (`•`), caselle (`☐`) e colonne separate da tabulazioni. Colori, caratteri e celle unite si perdono. Con il cursore in una tabella, le celle copiate da Excel la riempiono da lì in poi. Un indirizzo incollato su una parola selezionata la trasforma in link. Le tabelle oltre 1000 celle restano testo semplice.

## Esportare e stampare

**Una nota**: i pulsanti accanto al titolo la esportano in PDF o la stampano (`Ctrl+P`); gli stessi comandi sono nel clic destro sulla nota. La stampa apre la finestra di Microsoft Edge, con anteprima e scelta della stampante; chiusa quella, si torna all'app.

**Tutte**: dal pulsante sotto il +, in basso a sinistra: **Esporta tutto in PDF** o **in HTML**. Con più linguette c'è anche **Esporta tutti i file**: un capitolo per ciascuna, nello stesso ordine. Un unico documento con indice, tutte le note e le immagini; nella pagina HTML l'indice si apre e si chiude per file e per cartella; le note archiviate sono in fondo, il cestino resta fuori. La pagina HTML non ha bisogno di altri file né di Internet. Il PDF lo crea Microsoft Edge, già presente in Windows, sul PC.

## Aspetto

Sei temi nelle impostazioni. **Carta** imita un quaderno: foglio avorio, margine rosso, tratto di evidenziatore e righe che seguono il testo; le righe si possono togliere.

## Dettagli del Markdown

- Per scrivere un simbolo senza che formatti, metti prima una barra rovescia: `\*`. Nei percorsi di Windows la barra resta com'è.
- `[testo](#titolo)` porta alla nota con quel titolo o, se non c'è, al titolo dentro la nota aperta.
- L'evidenziatore ha cinque colori: giallo, oppure quello del pallino scritto dopo i segni, `==🟢verde==`, `==🔵azzurro==`, `==🔴rosa==`, `==🟣viola==`. Nel file i segni sono `<mark>` e `</mark>`, con lo stesso pallino.
- Le tabelle scritte senza barre ai lati (`a | b`) sono riconosciute.
- I titoli sottolineati con `===` o `---`, scritti da altri programmi, diventano `#` e `##` quando la nota viene salvata.
- Colori del codice: Bash, C/C++, C#, CSS, HTML, Java, JavaScript, JSON, PHP, PowerShell, Python, SQL, TypeScript, XML, YAML. Senza linguaggio il codice resta di un solo colore.
- Non sono supportati note a piè di pagina, link a riferimento, HTML nel testo, codice con quattro spazi di rientro: restano visibili come sono scritti.

## Immagini

Stanno nella cartella `immagini` accanto al file delle note: va sincronizzata insieme al file. Togliere un'immagine da una nota non cancella il file. Le immagini dal web non vengono scaricate.

## Sincronizzazione

Prima di ogni salvataggio l'app rilegge il file e unisce le modifiche nota per nota. Se la stessa nota è cambiata su due dispositivi, tiene entrambe le versioni.
Copie di sicurezza (una al giorno per ogni file di note, ultime 30): **Impostazioni → Copie di sicurezza → Apri la cartella**. Si trovano in `%LOCALAPPDATA%\PlainLeaf\backup`; con la versione dello Store, in `%LOCALAPPDATA%\Packages\lsgag.PlainLeaf…\LocalState\backup`.

## Sviluppo

- In VS Code: pannello **Esegui e debug**, scegli **PlainLeaf** e premi la freccia verde. Prima chiudi l'altra copia dell'app (icona → Esci).
- Mentre si sviluppa: **Terminale → Esegui attività → sviluppo**. Aggiorna l'app a ogni salvataggio e usa note di prova in `.dev`; `Ctrl+R` nel terminale la riavvia (serve dopo le modifiche ai `.xaml`).
- Creare l'exe: `Ctrl+Shift+B` in VS Code, poi scegli piccola, completa o entrambe. Da terminale: `.\pubblica.ps1`
- `dotnet run --project tests` esegue i test su formato, unione e salvataggio (pochi secondi)
- `dotnet run --project tests-ui -c Release -- veloce` prova le funzioni essenziali con mouse e tastiera veri, senza toccare il PC (circa 20 secondi). Al posto di `veloce`, parte del nome di uno o più gruppi prova solo quelli (`-- incolla tabella`); senza niente prova tutto (due minuti e mezzo), prima di una nuova versione
- I testi dell'interfaccia stanno in `src/Strings.cs`, nelle quattro lingue: i test segnalano quelli non tradotti
- Microsoft Store: `packaging\pack.ps1` crea il pacchetto, `store\make-listing.ps1` la scheda; tutti i passi in [store/README.md](store/README.md)

I dati restano sul PC: [informativa sulla privacy](PRIVACY.md).

Licenza [MIT](LICENSE).

Ispirata a [Binderus](https://github.com/binderus/binderus); editor basato su [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) (MIT).
