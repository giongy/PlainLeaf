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
Favorites, archive and trash
Tags anywhere in the text, to filter the notes with one click
Search in all the files at once, with the results grouped by file
Links between notes
Pictures pasted or dragged into a note
Paste from Word, Excel and web pages: lists, tables and bold stay as they are
All the notes, or all the files, exported to one PDF or one HTML page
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
• New look in three columns: files, folders and notes. Every folder has its color.
• Several notes files side by side, as tabs. Each one reopens where you left it.
• One search box at the top for all the files, with the results grouped by file.
• Notes and folders move to another file by dragging them onto its tab, pictures included.
• Folders shrink to a narrow column, to leave more room to the page.
• All the files exported to one PDF or one HTML page, with an index that opens and closes.
• Quick notes always go to the file and folder you choose.
• Filter by several tags together.
• New Neutral theme, and clearer messages in the colors of the app.
• Copying gives the text as you see it, without the Markdown signs.
• Tables: Ctrl+Z brings back rows and columns, the right-click menu copies the selected text, and writing below a table is easier.
• Settings: a button for the desktop shortcut and one for the folder with the daily backups.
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
Preferiti, archivio e cestino
Etichette in qualsiasi punto del testo, per filtrare le note con un clic
Ricerca in tutti i file insieme, con i risultati divisi per file
Link tra una nota e l'altra
Immagini incollate o trascinate dentro una nota
Incolla da Word, Excel e pagine web: elenchi, tabelle e grassetto restano tali
Tutte le note, o tutti i file, esportati in un solo PDF o in una pagina HTML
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
• Nuovo aspetto a tre colonne: file, cartelle e note. Ogni cartella ha il suo colore.
• Più file di note uno accanto all'altro, come linguette. Ognuno si riapre dove l'avevi lasciato.
• Una sola casella di ricerca in alto per tutti i file, con i risultati divisi per file.
• Note e cartelle si spostano in un altro file trascinandole sulla sua linguetta, immagini comprese.
• Le cartelle si riducono a una colonna stretta, per lasciare più spazio al foglio.
• Tutti i file esportati in un solo PDF o in una pagina HTML, con un indice che si apre e si chiude.
• Le note rapide vanno sempre nel file e nella cartella che scegli.
• Filtro con più etichette insieme.
• Nuovo tema Neutro, e messaggi più chiari nei colori dell'app.
• Copiare dà il testo che si vede, senza i segni del Markdown.
• Tabelle: Ctrl+Z riporta righe e colonne, il clic destro copia il testo selezionato, ed è più facile scrivere sotto una tabella.
• Impostazioni: un pulsante per il collegamento sul desktop e uno per la cartella delle copie di sicurezza di ogni giorno.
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
Favoritos, archivo y papelera
Etiquetas en cualquier punto del texto, para filtrar las notas con un clic
Búsqueda en todos los archivos a la vez, con los resultados agrupados por archivo
Enlaces entre notas
Imágenes pegadas o arrastradas dentro de una nota
Pega desde Word, Excel y páginas web: listas, tablas y negritas se conservan
Todas las notas, o todos los archivos, en un solo PDF o en una página HTML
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
• Nuevo aspecto en tres columnas: archivos, carpetas y notas. Cada carpeta tiene su color.
• Varios archivos de notas uno al lado del otro, como pestañas. Cada uno se abre donde lo dejaste.
• Una sola casilla de búsqueda, arriba, para todos los archivos, con los resultados agrupados por archivo.
• Las notas y carpetas pasan a otro archivo arrastrándolas a su pestaña, con sus imágenes.
• Las carpetas se reducen a una columna estrecha, para dejar más espacio a la hoja.
• Todos los archivos exportados a un solo PDF o a una página HTML, con un índice que se abre y se cierra.
• Las notas rápidas van siempre al archivo y a la carpeta que elijas.
• Filtro con varias etiquetas a la vez.
• Nuevo tema Neutro, y mensajes más claros con los colores de la aplicación.
• Al copiar se obtiene el texto tal como se ve, sin los signos de Markdown.
• Tablas: Ctrl+Z recupera filas y columnas, el clic derecho copia el texto seleccionado y es más fácil escribir debajo de una tabla.
• Configuración: un botón para el acceso directo en el escritorio y otro para la carpeta de las copias de seguridad diarias.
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
Favoris, archives et corbeille
Étiquettes n'importe où dans le texte, pour filtrer les notes d'un clic
Recherche dans tous les fichiers à la fois, avec les résultats classés par fichier
Liens entre les notes
Images collées ou glissées dans une note
Collez depuis Word, Excel et le web : listes, tableaux et gras sont conservés
Toutes les notes, ou tous les fichiers, dans un seul PDF ou une page HTML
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
• Nouvelle présentation en trois colonnes : fichiers, dossiers et notes. Chaque dossier a sa couleur.
• Plusieurs fichiers de notes côte à côte, en onglets. Chacun se rouvre là où vous l'aviez laissé.
• Un seul champ de recherche, en haut, pour tous les fichiers, avec les résultats classés par fichier.
• Notes et dossiers passent dans un autre fichier en les glissant sur son onglet, images comprises.
• Les dossiers se réduisent à une colonne étroite, pour laisser plus de place à la page.
• Tous les fichiers exportés dans un seul PDF ou une page HTML, avec un index qui s'ouvre et se ferme.
• Les notes rapides vont toujours dans le fichier et le dossier de votre choix.
• Filtre avec plusieurs étiquettes à la fois.
• Nouveau thème Neutre, et messages plus clairs aux couleurs de l'application.
• Copier donne le texte tel qu'on le voit, sans les signes du Markdown.
• Tableaux : Ctrl+Z rétablit les lignes et les colonnes, le clic droit copie le texte sélectionné, et il est plus facile d'écrire sous un tableau.
• Paramètres : un bouton pour le raccourci sur le bureau et un autre pour le dossier des sauvegardes quotidiennes.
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
