# Pubblicare PlainLeaf sul Microsoft Store

Testi, immagini e passi per la scheda dello Store. Il programma parla inglese (la lingua di default), italiano,
spagnolo e francese: c'è una scheda per lingua, ognuna con le sue schermate in [`images/<lingua>`](images).

Ciò che si carica in Partner Center sta tutto in `store\upload` (fuori da git):

- `PlainLeaf-<versione>.0.msix`, creato da `packaging\pack.ps1`, che toglie quelli delle versioni precedenti;
- `PlainLeaf-listing\` (CSV e immagini), creata da `store\make-listing.ps1`.

Le schermate si rifanno con `dotnet run --project tests-ui -c Release -- store` (un minuto senza toccare il PC, app
chiusa); icona e riquadro con `packaging\make-icon.ps1`.

## Passi

1. **Prenota il nome** in Partner Center: *Apps and games → New product → MSIX or PWA app* →
   `PlainLeaf – Markdown Notes`. Va scritto identico, con la lineetta lunga «–»: lo stesso nome sta in `DisplayName` nel
   manifesto. Nel programma resta «PlainLeaf».
2. **Identità del pacchetto**: i tre valori di *Product management → Product identity* devono coincidere con quelli di
   [`packaging/AppxManifest.xml`](../packaging/AppxManifest.xml). `Publisher` e `PublisherDisplayName` sono quelli
   dell'account, già giusti per SmartClip; `Name` è `lsgag.PlainLeafMarkdownNotes`, confermato il 24/12/2026. Se un giorno fosse
   diverso si corregge e si rilancia `packaging\pack.ps1`.
3. **Nuovo invio**, sezione per sezione come qui sotto. *Packages*: trascina il `.msix`.
4. *Store listings → Import listings → Import folder* → `store\upload\PlainLeaf-listing`. Se Partner Center rifiuta il
   CSV: *Export listings*, poi `store\make-listing.ps1 <file esportato>.csv` e di nuovo l'importazione.
5. *Submit to the Store*. La verifica di Microsoft richiede di solito da qualche ora a qualche giorno.

Versioni successive: alzare `<Version>` in `src\PlainLeaf.csproj` (tre numeri; lo Store ne vuole una più alta della
precedente), riscrivere le novità qui sotto, poi `packaging\pack.ps1` e `store\make-listing.ps1`.

**Prova prima di inviare** (facoltativa): con *Impostazioni → Sistema → Per sviluppatori → Modalità sviluppatore* attiva,
`Add-AppxPackage -Register packaging\out\layout\AppxManifest.xml`. Da provare: avvio con Windows, note già esistenti
ritrovate, nota rapida.

## Prezzi e disponibilità

- **Prezzo**: gratuito. **Mercati**: tutti. **Visibilità**: pubblica.

## Proprietà

- **Categoria**: Produttività (*Productivity*).
- **Informativa sulla privacy**: `https://github.com/giongy/PlainLeaf/blob/main/PRIVACY.md`
- **Sito web**: `https://github.com/giongy/PlainLeaf`
- **Contatto per il supporto**: `https://github.com/giongy/PlainLeaf/issues`
- **Il prodotto accede, raccoglie o trasmette informazioni personali?** Sì: apre le note dell'utente (restano sul PC,
  come dice l'informativa).
- **Requisiti di sistema**: tastiera e mouse. Windows 10 versione 1809 o successiva a 64 bit, già indicati dal
  pacchetto.
- Nessuna delle altre dichiarazioni (acquisti, accesso con account, contenuti per adulti) si applica.

Se viene chiesto perché serve `runFullTrust`:

```
PlainLeaf is a WPF desktop app. It needs full trust to read and write the notes file in the folder chosen by the user (for example OneDrive), to register its global keyboard shortcuts and to show its icon in the notification area.
```

## Classificazione per età

Questionario IARC: categoria **Utilità, produttività** (non un gioco, non social, non un browser). Rispondi **No** a
tutto: nessun contenuto sensibile, nessuna comunicazione tra utenti, nessuna posizione, nessun acquisto. Risultato atteso:
PEGI 3 / ESRB Everyone.

## In tutte le schede

- **Logo** (300 × 300): [`images/tile-300.png`](images/tile-300.png).
- **Schermate**: le otto della cartella della lingua, nell'ordine dei nomi, 1920 × 1080.
- **Copyright e marchi**: `© 2026 Luca Andreoli`
- **Termini di licenza aggiuntivi**: `Open source software under the MIT license: https://github.com/giongy/PlainLeaf/blob/main/LICENSE`
- **Sviluppato da**: `Luca Andreoli`

I blocchi di ogni lingua sono letti per posizione da `make-listing.ps1`: nome, descrizione breve, descrizione,
caratteristiche (al massimo 20 righe da 200 caratteri), termini di ricerca (al massimo 7), novità.

## English (en-US)

### Product name

```
PlainLeaf – Markdown Notes
```

### Short description

```
Lightweight notes for Windows, all in one Markdown text file that is yours. Folders, tags, tables and checklists, formatted while you write. No account, no ads.
```

### Description

```
PlainLeaf is a lightweight note-taking app for Windows. Your folders and notes are in one Markdown text file: you choose where to keep it, and any text editor can open it, today and in twenty years. To keep work and home apart, open several files: each one is a colored tab at the side.

You do not need to know Markdown. What you write looks like a document straight away: headings, bold, highlights, lists, checkboxes, tables, code, pictures. Use the buttons, the usual shortcuts, or type / on an empty line and choose from the menu.

Notes are kept in folders and subfolders that you drag where you want. Write a tag such as #work anywhere in a note and it appears on the left: one click shows the notes that have it. The search box at the top looks through all the files at once, and links take you from one note to another.

An idea while you are doing something else? Ctrl+Alt+N opens a small window from any program: write, press Ctrl+Enter, and the note is saved.

Made to be trusted:
• notes save themselves, with a backup every day;
• keep the file in OneDrive or another synchronized folder to find it on your other PCs: if two of them have changed it, the changes are merged note by note, and nothing is lost;
• no account, no ads, no Internet connection: the app sends nothing to anyone.

PlainLeaf is open source, under the MIT license. It speaks English, Italian, Spanish and French.
```

### Product features

```
All the notes in one Markdown text file, readable with any editor
Formatted while you write: headings, bold, italic, highlights in five colors, lists, quotes, code
Tables you fill in cell by cell, with Tab and Enter
Checklists to tick with a click
The / menu to insert headings, lists, tables and pictures from the keyboard
Several files side by side, as colored tabs
Folders and subfolders in color, rearranged by dragging, also from one file to another
Favorites, archive and trash, and a padlock for the notes you do not want to change by mistake
Tags anywhere in the text, to filter the notes with one click
Search in all the files at once, with the results grouped by file
Links between notes
Pictures pasted or dragged into a note
Paste from Word, Excel and web pages: lists, tables and bold stay as they are
One note printed or exported to PDF; all the notes, or all the files, in one PDF or one HTML page
Quick note from any program with a keyboard shortcut of your choice
Saves by itself, with a backup every day for the last 30 days
Changes made on two PCs merged note by note
Six themes, light, dark or like ruled paper, or the one of Windows
Starts with Windows, if you want, hidden next to the clock
In English, Italian, Spanish and French, with no account, no ads and no Internet connection
```

### Search terms

```
markdown
notes
note taking
markdown editor
quick notes
checklist
plain text notes
```

### What's new in this version

```
• Every new file starts with a guide: a locked note that shows what the app does. The ? button opens it, or makes it again.
• Export a single note to PDF, or print it with Ctrl+P: two new buttons beside the title, also in the right-click menu.
• A padlock for your notes: a locked note cannot be changed by mistake. To edit it, remove the padlock and confirm.
• Writing works like in a word processor: split a word in italics, break a line in bold, delete or join lines, and the formatting follows the letters. No Markdown signs left around.
• Links open in a small window, to change their text and address.
• Star and padlock beside the title of the note, and a tidier right-click menu.
• Messages appear at the bottom of the page and no longer move the text.
• The name of the folder and the new note button are above the list of notes.
• Code blocks: several lines of code become one block, and Code or Clear formatting turns it back into text.
• Text no longer runs under the scroll bar, and the right-click menu says when a note is locked.
• The app opens faster, and the daily backup is made even if you never close it.
```

### Screenshot captions

| File | Caption |
| --- | --- |
| `1-overview.png` | Your notes, plain and simple: folders, tags, tables and checklists, in text files that are yours. |
| `2-formatting.png` | Bold, highlights, tables, code and quotes, formatted while you write. |
| `3-slash-menu.png` | Type / on an empty line and choose: headings, lists, checkboxes, tables, pictures. |
| `4-folders.png` | A tab for each file, folders in color, tags to find a note with one click. |
| `5-search.png` | One search box for all the files, with the results grouped by file. |
| `6-quick-note.png` | Ctrl+Alt+N opens a quick note from any program. |
| `7-one-file.png` | Your notes are in a Markdown file, which any editor can open. |
| `8-themes.png` | Six themes, light, dark or like ruled paper, or the one of Windows. |
| `9-guide.png` | Every new file starts with a guide: a locked note that shows what the app does. |

## Italiano (it-IT)

### Nome del prodotto

```
PlainLeaf – Markdown Notes
```

### Descrizione breve

```
Note leggere per Windows, tutte in un solo file di testo Markdown che resta tuo. Cartelle, etichette, tabelle e caselle, già formattate mentre scrivi. Nessun account, nessuna pubblicità.
```

### Descrizione

```
PlainLeaf è un'app leggera per prendere note su Windows. Le cartelle e le note stanno in un solo file di testo Markdown: scegli tu dove tenerlo, e si apre con qualsiasi editor, oggi e tra vent'anni. Per tenere separati lavoro e casa apri più file: ognuno è una linguetta colorata a lato.

Non serve conoscere Markdown. Quello che scrivi prende subito l'aspetto di un documento: titoli, grassetto, evidenziato, elenchi, caselle, tabelle, codice, immagini. Usa i pulsanti, le scorciatoie di sempre, oppure scrivi / su una riga vuota e scegli dal menu.

Le note stanno in cartelle e sottocartelle da trascinare dove vuoi. Scrivi un'etichetta come #lavoro in qualsiasi punto di una nota e la ritrovi a sinistra: un clic mostra le note che la contengono. La casella di ricerca in alto guarda in tutti i file insieme, e i link portano da una nota all'altra.

Un'idea mentre fai altro? Ctrl+Alt+N apre una piccola finestra da qualsiasi programma: scrivi, premi Ctrl+Invio, e la nota è salvata.

Pensata per fidarsi:
• le note si salvano da sole, con una copia di sicurezza al giorno;
• tieni il file su OneDrive o in un'altra cartella sincronizzata per ritrovarlo sugli altri PC: se è stato modificato su due PC, le modifiche vengono unite nota per nota, senza perdere niente;
• nessun account, nessuna pubblicità, nessuna connessione a Internet: l'app non invia niente a nessuno.

PlainLeaf è open source, con licenza MIT. Parla italiano, inglese, spagnolo e francese.
```

### Caratteristiche del prodotto

```
Tutte le note in un solo file di testo Markdown, leggibile con qualsiasi editor
Formattazione mentre scrivi: titoli, grassetto, corsivo, evidenziato in cinque colori, elenchi, citazioni, codice
Tabelle da compilare cella per cella, con Tab e Invio
Elenchi di cose da fare da spuntare con un clic
Il menu / per inserire titoli, elenchi, tabelle e immagini dalla tastiera
Più file uno accanto all'altro, come linguette colorate
Cartelle e sottocartelle a colori, da riordinare trascinando, anche da un file all'altro
Preferiti, archivio e cestino, e un lucchetto per le note da non modificare per sbaglio
Etichette in qualsiasi punto del testo, per filtrare le note con un clic
Ricerca in tutti i file insieme, con i risultati divisi per file
Link tra una nota e l'altra
Immagini incollate o trascinate dentro una nota
Incolla da Word, Excel e pagine web: elenchi, tabelle e grassetto restano tali
Una nota stampata o esportata in PDF; tutte le note, o tutti i file, in un solo PDF o in una pagina HTML
Nota rapida da qualsiasi programma, con una scorciatoia a tua scelta
Si salva da sola, con una copia di sicurezza al giorno per gli ultimi 30 giorni
Modifiche fatte su due PC unite nota per nota
Sei temi, chiari, scuri o come un quaderno a righe, oppure quello di Windows
Avvio con Windows, se vuoi, nascosta vicino all'orologio
In italiano, inglese, spagnolo e francese, senza account, pubblicità né connessione a Internet
```

### Termini di ricerca

```
markdown
note
appunti
prendere appunti
editor markdown
note rapide
lista cose da fare
```

### Novità di questa versione

```
• Ogni file nuovo comincia con una guida: una nota bloccata che mostra cosa fa l'app. Il pulsante ? la apre, o la ricrea.
• Una nota sola si esporta in PDF o si stampa con Ctrl+P: due pulsanti nuovi accanto al titolo, anche nel clic destro.
• Un lucchetto per le note: una nota bloccata non si modifica per sbaglio. Per cambiarla togli il lucchetto e confermi.
• Si scrive come in un programma di scrittura: spezzi una parola in corsivo, vai a capo dentro il grassetto, cancelli o unisci righe, e il formato segue le lettere. Nessun segno di Markdown lasciato in giro.
• I link si aprono in una piccola finestra, per cambiarne testo e indirizzo.
• Stella e lucchetto accanto al titolo della nota, e un menu del clic destro più ordinato.
• I messaggi compaiono in fondo alla pagina e non spostano più il testo.
• Il nome della cartella e il pulsante per una nuova nota stanno sopra l'elenco delle note.
• Blocchi di codice: più righe di codice diventano un blocco solo, e Codice o Pulisci formattazione lo riportano a testo.
• Il testo non finisce più sotto la barra di scorrimento, e il clic destro dice quando la nota è bloccata.
• L'app si apre più in fretta, e la copia di sicurezza del giorno si fa anche se non la chiudi mai.
```

### Didascalie delle schermate

| File | Didascalia |
| --- | --- |
| `1-overview.png` | Le tue note, semplici: cartelle, etichette, tabelle e caselle, in file di testo che restano tuoi. |
| `2-formatting.png` | Grassetto, evidenziato, tabelle, codice e citazioni, già formattati mentre scrivi. |
| `3-slash-menu.png` | Scrivi / su una riga vuota e scegli: titoli, elenchi, caselle, tabelle, immagini. |
| `4-folders.png` | Una linguetta per ogni file, cartelle a colori, etichette per ritrovare una nota con un clic. |
| `5-search.png` | Una sola casella di ricerca per tutti i file, con i risultati divisi per file. |
| `6-quick-note.png` | Ctrl+Alt+N apre una nota rapida da qualsiasi programma. |
| `7-one-file.png` | Le note stanno in un file Markdown, che si apre con qualsiasi editor. |
| `8-themes.png` | Sei temi, chiari, scuri o come un quaderno a righe, oppure quello di Windows. |
| `9-guide.png` | Ogni file nuovo comincia con una guida: una nota bloccata che mostra cosa fa l'app. |

## Español (es-ES)

### Nombre del producto

```
PlainLeaf – Markdown Notes
```

### Descripción breve

```
Notas ligeras para Windows, todas en un solo archivo de texto Markdown que es tuyo. Carpetas, etiquetas, tablas y casillas, con formato mientras escribes. Sin cuenta ni anuncios.
```

### Descripción

```
PlainLeaf es una aplicación ligera para tomar notas en Windows. Tus carpetas y notas están en un solo archivo de texto Markdown: tú eliges dónde guardarlo, y se abre con cualquier editor, hoy y dentro de veinte años. Para separar el trabajo de la casa, abre varios archivos: cada uno es una pestaña de color a un lado.

No hace falta saber Markdown. Lo que escribes toma enseguida el aspecto de un documento: títulos, negrita, resaltado, listas, casillas, tablas, código, imágenes. Usa los botones, los atajos de siempre, o escribe / en una línea vacía y elige en el menú.

Las notas se guardan en carpetas y subcarpetas que arrastras donde quieras. Escribe una etiqueta como #trabajo en cualquier punto de una nota y aparecerá a la izquierda: un clic muestra las notas que la contienen. La casilla de búsqueda, arriba, mira en todos los archivos a la vez, y los enlaces te llevan de una nota a otra.

¿Una idea mientras haces otra cosa? Ctrl+Alt+N abre una pequeña ventana desde cualquier programa: escribe, pulsa Ctrl+Intro, y la nota queda guardada.

Pensada para confiar en ella:
• las notas se guardan solas, con una copia de seguridad al día;
• guarda el archivo en OneDrive o en otra carpeta sincronizada para encontrarlo en tus otros PC: si se ha modificado en dos de ellos, los cambios se unen nota por nota, sin perder nada;
• sin cuenta, sin anuncios, sin conexión a Internet: la aplicación no envía nada a nadie.

PlainLeaf es de código abierto, con licencia MIT. Habla español, inglés, italiano y francés.
```

### Características del producto

```
Todas las notas en un solo archivo de texto Markdown, legible con cualquier editor
Formato mientras escribes: títulos, negrita, cursiva, resaltado en cinco colores, listas, citas, código
Tablas que se rellenan celda a celda, con Tab e Intro
Listas de tareas que se marcan con un clic
El menú / para insertar títulos, listas, tablas e imágenes desde el teclado
Varios archivos uno al lado del otro, como pestañas de color
Carpetas y subcarpetas a color, que se ordenan arrastrando, también de un archivo a otro
Favoritos, archivo y papelera, y un candado para las notas que no quieres modificar por error
Etiquetas en cualquier punto del texto, para filtrar las notas con un clic
Búsqueda en todos los archivos a la vez, con los resultados agrupados por archivo
Enlaces entre notas
Imágenes pegadas o arrastradas dentro de una nota
Pega desde Word, Excel y páginas web: listas, tablas y negritas se conservan
Una nota impresa o exportada a PDF; todas las notas, o todos los archivos, en un solo PDF o en una página HTML
Nota rápida desde cualquier programa, con el atajo que elijas
Se guarda sola, con una copia de seguridad al día de los últimos 30 días
Cambios hechos en dos PC unidos nota por nota
Seis temas, claros, oscuros o como un cuaderno rayado, o el de Windows
Inicio con Windows, si quieres, oculta junto al reloj
En español, inglés, italiano y francés, sin cuenta, sin anuncios y sin conexión a Internet
```

### Términos de búsqueda

```
markdown
notas
tomar notas
editor markdown
notas rápidas
lista de tareas
bloc de notas
```

### Novedades de esta versión

```
• Cada archivo nuevo empieza con una guía: una nota bloqueada que muestra lo que hace la aplicación. El botón ? la abre, o la vuelve a crear.
• Una sola nota se exporta a PDF o se imprime con Ctrl+P: dos botones nuevos junto al título, también en el menú del clic derecho.
• Un candado para tus notas: una nota bloqueada no se modifica por error. Para cambiarla, quita el candado y confirma.
• Se escribe como en un procesador de textos: divides una palabra en cursiva, saltas de línea dentro de la negrita, borras o unes líneas, y el formato sigue a las letras. Sin signos de Markdown sueltos.
• Los enlaces se abren en una pequeña ventana, para cambiar su texto y su dirección.
• Estrella y candado junto al título de la nota, y un menú del clic derecho más ordenado.
• Los mensajes aparecen al pie de la página y ya no mueven el texto.
• El nombre de la carpeta y el botón de nueva nota están encima de la lista de notas.
• Bloques de código: varias líneas de código forman un solo bloque, y Código o Borrar formato lo devuelven a texto.
• El texto ya no queda debajo de la barra de desplazamiento, y el clic derecho avisa si la nota está bloqueada.
• La aplicación se abre más rápido, y la copia de seguridad diaria se hace aunque nunca la cierres.
```

### Leyendas de las capturas

| Archivo | Leyenda |
| --- | --- |
| `1-overview.png` | Tus notas, así de simple: carpetas, etiquetas, tablas y casillas, en archivos de texto que son tuyos. |
| `2-formatting.png` | Negrita, resaltado, tablas, código y citas, con formato mientras escribes. |
| `3-slash-menu.png` | Escribe / en una línea vacía y elige: títulos, listas, casillas, tablas, imágenes. |
| `4-folders.png` | Una pestaña para cada archivo, carpetas a color, etiquetas para encontrar una nota con un clic. |
| `5-search.png` | Una sola casilla de búsqueda para todos los archivos, con los resultados agrupados por archivo. |
| `6-quick-note.png` | Ctrl+Alt+N abre una nota rápida desde cualquier programa. |
| `7-one-file.png` | Tus notas están en un archivo Markdown, que se abre con cualquier editor. |
| `8-themes.png` | Seis temas, claros, oscuros o como un cuaderno rayado, o el de Windows. |
| `9-guide.png` | Cada archivo nuevo empieza con una guía: una nota bloqueada que muestra lo que hace la aplicación. |

## Français (fr-FR)

### Nom du produit

```
PlainLeaf – Markdown Notes
```

### Description brève

```
Des notes légères pour Windows, toutes dans un seul fichier texte Markdown qui reste le vôtre. Dossiers, étiquettes, tableaux et cases à cocher, mis en forme pendant que vous écrivez. Ni compte, ni publicité.
```

### Description

```
PlainLeaf est une application légère pour prendre des notes sous Windows. Vos dossiers et vos notes sont dans un seul fichier texte Markdown : vous choisissez où le garder, et n'importe quel éditeur peut l'ouvrir, aujourd'hui comme dans vingt ans. Pour séparer le travail et la maison, ouvrez plusieurs fichiers : chacun est un onglet de couleur sur le côté.

Pas besoin de connaître Markdown. Ce que vous écrivez prend tout de suite l'aspect d'un document : titres, gras, surligné, listes, cases à cocher, tableaux, code, images. Utilisez les boutons, les raccourcis habituels, ou tapez / sur une ligne vide et choisissez dans le menu.

Les notes sont rangées dans des dossiers et sous-dossiers à glisser où vous voulez. Écrivez une étiquette comme #travail n'importe où dans une note et elle apparaît à gauche : un clic affiche les notes qui la contiennent. Le champ de recherche, en haut, parcourt tous les fichiers à la fois, et les liens mènent d'une note à l'autre.

Une idée pendant que vous faites autre chose ? Ctrl+Alt+N ouvre une petite fenêtre depuis n'importe quel programme : écrivez, appuyez sur Ctrl+Entrée, et la note est enregistrée.

Conçue pour qu'on puisse s'y fier :
• les notes s'enregistrent toutes seules, avec une sauvegarde par jour ;
• gardez le fichier dans OneDrive ou un autre dossier synchronisé pour le retrouver sur vos autres PC : s'il a été modifié sur deux d'entre eux, les modifications sont fusionnées note par note, sans rien perdre ;
• ni compte, ni publicité, ni connexion à Internet : l'application n'envoie rien à personne.

PlainLeaf est open source, sous licence MIT. Elle parle français, anglais, italien et espagnol.
```

### Fonctionnalités du produit

```
Toutes les notes dans un seul fichier texte Markdown, lisible avec n'importe quel éditeur
Mise en forme pendant que vous écrivez : titres, gras, italique, surligné en cinq couleurs, listes, citations, code
Tableaux à remplir cellule par cellule, avec Tab et Entrée
Listes de tâches à cocher d'un clic
Le menu / pour insérer titres, listes, tableaux et images depuis le clavier
Plusieurs fichiers côte à côte, en onglets de couleur
Dossiers et sous-dossiers en couleur, à réorganiser en les glissant, même d'un fichier à l'autre
Favoris, archives et corbeille, et un cadenas pour les notes à ne pas modifier par erreur
Étiquettes n'importe où dans le texte, pour filtrer les notes d'un clic
Recherche dans tous les fichiers à la fois, avec les résultats classés par fichier
Liens entre les notes
Images collées ou glissées dans une note
Collez depuis Word, Excel et le web : listes, tableaux et gras sont conservés
Une note imprimée ou exportée en PDF ; toutes les notes, ou tous les fichiers, dans un seul PDF ou une page HTML
Note rapide depuis n'importe quel programme, avec le raccourci de votre choix
Enregistrement automatique, avec une sauvegarde par jour pour les 30 derniers jours
Modifications faites sur deux PC fusionnées note par note
Six thèmes, clairs, sombres ou comme un cahier ligné, ou celui de Windows
Lancement avec Windows, si vous voulez, masquée près de l'horloge
En français, anglais, italien et espagnol, sans compte, sans publicité et sans connexion à Internet
```

### Termes de recherche

```
markdown
notes
prise de notes
éditeur markdown
notes rapides
liste de tâches
bloc-notes
```

### Nouveautés de cette version

```
• Chaque nouveau fichier commence par un guide : une note verrouillée qui montre ce que fait l'application. Le bouton ? l'ouvre, ou le recrée.
• Une seule note s'exporte en PDF ou s'imprime avec Ctrl+P : deux nouveaux boutons à côté du titre, aussi dans le menu du clic droit.
• Un cadenas pour vos notes : une note verrouillée ne se modifie pas par erreur. Pour la changer, retirez le cadenas et confirmez.
• On écrit comme dans un traitement de texte : coupez un mot en italique, allez à la ligne dans le gras, supprimez ou joignez des lignes, et la mise en forme suit les lettres. Aucun signe Markdown ne traîne.
• Les liens s'ouvrent dans une petite fenêtre, pour changer leur texte et leur adresse.
• Étoile et cadenas à côté du titre de la note, et un menu du clic droit mieux rangé.
• Les messages s'affichent en bas de la page et ne déplacent plus le texte.
• Le nom du dossier et le bouton de nouvelle note sont au-dessus de la liste des notes.
• Blocs de code : plusieurs lignes de code forment un seul bloc, et Code ou Effacer la mise en forme le ramène à du texte.
• Le texte ne passe plus sous la barre de défilement, et le clic droit indique quand la note est verrouillée.
• L'application s'ouvre plus vite, et la sauvegarde du jour se fait même si vous ne la fermez jamais.
```

### Légendes des captures

| Fichier | Légende |
| --- | --- |
| `1-overview.png` | Vos notes, tout simplement : dossiers, étiquettes, tableaux et cases à cocher, dans des fichiers texte qui restent les vôtres. |
| `2-formatting.png` | Gras, surligné, tableaux, code et citations, mis en forme pendant que vous écrivez. |
| `3-slash-menu.png` | Tapez / sur une ligne vide et choisissez : titres, listes, cases à cocher, tableaux, images. |
| `4-folders.png` | Un onglet par fichier, des dossiers en couleur, des étiquettes pour retrouver une note d'un clic. |
| `5-search.png` | Un seul champ de recherche pour tous les fichiers, avec les résultats classés par fichier. |
| `6-quick-note.png` | Ctrl+Alt+N ouvre une note rapide depuis n'importe quel programme. |
| `7-one-file.png` | Vos notes sont dans un fichier Markdown, que tout éditeur peut ouvrir. |
| `8-themes.png` | Six thèmes, clairs, sombres ou comme un cahier ligné, ou celui de Windows. |
| `9-guide.png` | Chaque nouveau fichier commence par un guide : une note verrouillée qui montre ce que fait l'application. |
