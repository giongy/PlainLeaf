namespace PlainLeaf;

/// <summary>
/// The note that shows what the app does by using it: locked, it starts every new notes file, and the "?" opens it.
/// A translation is a whole text and not a list of pieces: the four have the same parts, in the same order.
/// </summary>
public static class Guide
{
    /// <summary>The text of a new file: the guide, and the empty note its links lead to.</summary>
    public static string NewFile => new Notebook
    {
        Folders = [new Folder { Name = L.T("Appunti"), Notes = [Fill(new Note(), L.Code), new Note { Title = L.T("Nuova nota") }] }]
    }.Serialize();

    /// <summary>The guide of a file in the language of the interface: the one there is, also deleted or in another language, or a new one.
    /// A new one goes in the folder of the quick notes, when there is one, or in the one of the first notes.</summary>
    public static Note In(Notebook book, string quickFolder, out bool changed)
    {
        changed = false;
        string title = Page(L.Code).Title;
        if (book.NotesIn(Zone.Active).Concat(book.NotesIn(Zone.Archive)).FirstOrDefault(n => n.Title == title) is { } known) return known;
        changed = true;
        // Only as the app wrote it: what has been changed by hand is left alone.
        var old = book.NotesIn(Zone.Active).Concat(book.NotesIn(Zone.Trash)).FirstOrDefault(n => L.Codes.Any(c => Page(c) == (n.Title, n.Body)));
        if (old == null) Home(book, quickFolder).Notes.Insert(0, old = new Note());
        else if (book.NotesIn(Zone.Trash).Contains(old)) book.Send(old, Zone.Active);
        return Fill(old, L.Code);
    }

    static Folder Home(Notebook book, string quickFolder) =>
        (quickFolder == "" ? null : book.FindFolder(quickFolder))
        ?? book.Need(L.T("Appunti"));

    static Note Fill(Note note, string code)
    {
        (note.Title, note.Body) = Page(code);
        note.Locked = true;
        return note;
    }

    static (string Title, string Body) Page(string code)
    {
        var (title, body) = code switch { "en" => English, "fr" => French, "es" => Spanish, _ => Italian };
        return (title, body.ReplaceLineEndings("\n"));
    }

    static (string, string) Italian => ("Guida a PlainLeaf", """
        Questa nota mostra cosa sa fare PlainLeaf, usandolo. Ha il **lucchetto**, così non si modifica per sbaglio: per fare prove usa [[Nuova nota]].

        > Non ti serve più? Clic destro sulla nota nell'elenco, **Elimina**: il pulsante **?** in basso a destra la fa tornare. Per modificarla, clic sul lucchetto accanto al titolo.

        # Scrivere

        Seleziona una parola e usa la barra in alto, oppure i tasti:

        - **grassetto** con Ctrl+B
        - *corsivo* con Ctrl+I
        - ==evidenziato== con Ctrl+H, anche in ==🟢verde==, ==🔵azzurro==, ==🔴rosa== e ==🟣viola==
        - ~~barrato~~ dalla barra
        - `codice` con Ctrl+E

        Per tutto il resto scrivi **/** su una riga vuota: si apre il menu con titoli, elenchi, tabelle, immagini e la data di oggi.

        ## Elenchi e cose da fare

        - [x] Aprire PlainLeaf
        - [ ] Segnare una cosa come fatta, con un clic sulla casella
        - [ ] Provare la nota rapida

        1. Tab porta la riga un livello più dentro
            - come questa
        2. Shift+Tab la riporta fuori

        ## Tabelle

        | Spesa | Quantità | Prezzo |
        | --- | :---: | ---: |
        | Pane | 1 | 2,50 € |
        | Mele | 6 | **3,00 €** |

        Tab passa alla cella a destra, Invio a quella sotto. I pulsanti sotto la tabella aggiungono righe e colonne. Le celle copiate da Excel restano una tabella.

        ## Codice

        ```python
        # Il linguaggio si sceglie dall'etichetta in alto
        prezzo = 2.50
        print("Totale:", prezzo * 4)
        ```

        ## Immagini

        Incolla un'immagine con Ctrl+V o trascina qui il suo file. Il clic destro ne cambia la dimensione.

        # Collegare e ritrovare

        - Scrivi `[[` per collegare un'altra nota, come [[Nuova nota]]: un clic la apre.
        - Ctrl+K crea un link a una pagina web, come [PlainLeaf su GitHub](https://github.com/giongy/PlainLeaf).
        - Un'etichetta come #esempio compare nella barra a sinistra: un clic mostra le note che ce l'hanno.
        - Ctrl+F cerca nelle note di tutti i file.

        # Mettere in ordine

        - Trascina note e cartelle per riordinarle. Una cartella trascinata su un'altra diventa sua sottocartella.
        - La **stella** accanto al titolo mette la nota tra i preferiti, il **lucchetto** la blocca.
        - Con il clic destro su una nota la sposti, la archivi o la elimini. Le note eliminate restano nel cestino finché non lo svuoti.

        # File, stampa e copie

        - Tutte le note stanno in **un solo file** Markdown, che si apre anche con il Blocco note. Si salvano da sole.
        - Il pulsante **+** in basso a sinistra crea o apre un altro file: ogni file ha la sua linguetta.
        - I pulsanti accanto al titolo esportano la nota in PDF o la stampano. Quello sotto il + esporta tutte le note, in PDF o HTML.
        - Con il file in OneDrive ritrovi le note sugli altri PC. Se la stessa nota cambia su due PC, restano entrambe le versioni.
        - Una copia di sicurezza al giorno: la cartella si apre dalle impostazioni.

        # Tasti

        | Tasto | Cosa fa |
        | --- | --- |
        | Ctrl+Alt+N | nota rapida, da qualsiasi programma |
        | Ctrl+Alt+M | apre PlainLeaf, da qualsiasi programma |
        | Ctrl+N | nuova nota |
        | Ctrl+Shift+N | nuova cartella |
        | Ctrl+F | cerca |
        | Ctrl+P | stampa la nota |
        | Ctrl+Shift+V | incolla solo il testo |
        | Ctrl+Z | annulla |

        ---

        I primi due funzionano finché l'app è aperta: per averli sempre pronti, scegli nelle **impostazioni** di lasciarla vicino all'orologio. Lì si cambiano anche i tasti, il tema e la lingua.
        """);

    static (string, string) English => ("PlainLeaf guide", """
        This note shows what PlainLeaf can do, by using it. It has a **padlock**, so it cannot be changed by mistake: to try things out, use [[New note]].

        > Don't need it any more? Right-click the note in the list, **Delete**: the **?** button at the bottom right brings it back. To edit it, click the padlock next to the title.

        # Writing

        Select a word and use the bar at the top, or the keys:

        - **bold** with Ctrl+B
        - *italic* with Ctrl+I
        - ==highlight== with Ctrl+H, also in ==🟢green==, ==🔵blue==, ==🔴pink== and ==🟣violet==
        - ~~strikethrough~~ from the bar
        - `code` with Ctrl+E

        For everything else, type **/** on an empty line: a menu opens with headings, lists, tables, pictures and today's date.

        ## Lists and to-dos

        - [x] Open PlainLeaf
        - [ ] Mark something as done, with a click on its box
        - [ ] Try the quick note

        1. Tab moves the line one level in
            - like this one
        2. Shift+Tab moves it back out

        ## Tables

        | Shopping | Quantity | Price |
        | --- | :---: | ---: |
        | Bread | 1 | $2.50 |
        | Apples | 6 | **$3.00** |

        Tab goes to the cell on the right, Enter to the one below. The buttons under the table add rows and columns. Cells copied from Excel stay a table.

        ## Code

        ```python
        # Choose the language from the label at the top
        price = 2.50
        print("Total:", price * 4)
        ```

        ## Pictures

        Paste a picture with Ctrl+V, or drag its file here. Right-click it to change its size.

        # Linking and finding

        - Type `[[` to link another note, such as [[New note]]: a click opens it.
        - Ctrl+K makes a link to a web page, such as [PlainLeaf on GitHub](https://github.com/giongy/PlainLeaf).
        - A tag such as #example appears in the bar on the left: a click shows the notes that have it.
        - Ctrl+F searches the notes of all the files.

        # Keeping things tidy

        - Drag notes and folders to rearrange them. A folder dragged onto another becomes its subfolder.
        - The **star** next to the title adds the note to the favorites, the **padlock** locks it.
        - Right-click a note to move, archive or delete it. Deleted notes stay in the trash until you empty it.

        # Files, printing and copies

        - All the notes are in **a single file**, in Markdown, which Notepad can open too. They save themselves.
        - The **+** button at the bottom left creates or opens another file: each file has its own tab.
        - The buttons next to the title export the note to PDF or print it. The one below the + exports all the notes, to PDF or HTML.
        - With the file in OneDrive, your notes are on your other PCs too. If the same note changes on two PCs, both versions are kept.
        - One backup copy a day: open their folder from the settings.

        # Keys

        | Keys | What they do |
        | --- | --- |
        | Ctrl+Alt+N | quick note, from any program |
        | Ctrl+Alt+M | opens PlainLeaf, from any program |
        | Ctrl+N | new note |
        | Ctrl+Shift+N | new folder |
        | Ctrl+F | search |
        | Ctrl+P | print the note |
        | Ctrl+Shift+V | paste the text only |
        | Ctrl+Z | undo |

        ---

        The first two work while the app is open: to have them always ready, choose in the **settings** to keep it next to the clock. There you can also change the keys, the theme and the language.
        """);

    static (string, string) French => ("Guide de PlainLeaf", """
        Cette note montre ce que PlainLeaf sait faire, en l'utilisant. Elle a un **cadenas**, pour ne pas être modifiée par erreur : pour faire des essais, utilisez [[Nouvelle note]].

        > Vous n'en avez plus besoin ? Clic droit sur la note dans la liste, **Supprimer** : le bouton **?** en bas à droite la fait revenir. Pour la modifier, cliquez sur le cadenas à côté du titre.

        # Écrire

        Sélectionnez un mot et utilisez la barre en haut, ou les touches :

        - **gras** avec Ctrl+B
        - *italique* avec Ctrl+I
        - ==surligné== avec Ctrl+H, aussi en ==🟢vert==, ==🔵bleu==, ==🔴rose== et ==🟣violet==
        - ~~barré~~ depuis la barre
        - `code` avec Ctrl+E

        Pour tout le reste, tapez **/** sur une ligne vide : un menu s'ouvre avec les titres, les listes, les tableaux, les images et la date du jour.

        ## Listes et tâches

        - [x] Ouvrir PlainLeaf
        - [ ] Marquer une tâche comme faite, d'un clic sur sa case
        - [ ] Essayer la note rapide

        1. Tab décale la ligne d'un niveau vers l'intérieur
            - comme celle-ci
        2. Maj+Tab la ramène vers l'extérieur

        ## Tableaux

        | Courses | Quantité | Prix |
        | --- | :---: | ---: |
        | Pain | 1 | 2,50 € |
        | Pommes | 6 | **3,00 €** |

        Tab passe à la cellule de droite, Entrée à celle du dessous. Les boutons sous le tableau ajoutent des lignes et des colonnes. Les cellules copiées depuis Excel restent un tableau.

        ## Code

        ```python
        # Le langage se choisit depuis l'étiquette en haut
        prix = 2.50
        print("Total :", prix * 4)
        ```

        ## Images

        Collez une image avec Ctrl+V, ou glissez son fichier ici. Un clic droit permet de changer sa taille.

        # Relier et retrouver

        - Tapez `[[` pour créer un lien vers une autre note, comme [[Nouvelle note]] : un clic l'ouvre.
        - Ctrl+K crée un lien vers une page web, comme [PlainLeaf sur GitHub](https://github.com/giongy/PlainLeaf).
        - Une étiquette comme #exemple apparaît dans la barre de gauche : un clic affiche les notes qui la contiennent.
        - Ctrl+F cherche dans les notes de tous les fichiers.

        # Ranger

        - Glissez les notes et les dossiers pour les réorganiser. Un dossier glissé sur un autre devient son sous-dossier.
        - L'**étoile** à côté du titre ajoute la note aux favoris, le **cadenas** la verrouille.
        - Un clic droit sur une note permet de la déplacer, de l'archiver ou de la supprimer. Les notes supprimées restent dans la corbeille jusqu'à ce que vous la vidiez.

        # Fichiers, impression et copies

        - Toutes les notes sont dans **un seul fichier** Markdown, que le Bloc-notes peut aussi ouvrir. Elles s'enregistrent toutes seules.
        - Le bouton **+** en bas à gauche crée ou ouvre un autre fichier : chaque fichier a son onglet.
        - Les boutons à côté du titre exportent la note en PDF ou l'impriment. Celui sous le + exporte toutes les notes, en PDF ou HTML.
        - Avec le fichier dans OneDrive, vous retrouvez vos notes sur vos autres PC. Si la même note change sur deux PC, les deux versions sont conservées.
        - Une copie de sauvegarde par jour : leur dossier s'ouvre depuis les paramètres.

        # Touches

        | Touches | Effet |
        | --- | --- |
        | Ctrl+Alt+N | note rapide, depuis n'importe quel programme |
        | Ctrl+Alt+M | ouvre PlainLeaf, depuis n'importe quel programme |
        | Ctrl+N | nouvelle note |
        | Ctrl+Maj+N | nouveau dossier |
        | Ctrl+F | rechercher |
        | Ctrl+P | imprimer la note |
        | Ctrl+Maj+V | coller le texte seul |
        | Ctrl+Z | annuler |

        ---

        Les deux premiers raccourcis fonctionnent tant que l'application est ouverte : pour les avoir toujours prêts, choisissez dans les **paramètres** de la garder près de l'horloge. Vous pouvez aussi y changer les touches, le thème et la langue.
        """);

    static (string, string) Spanish => ("Guía de PlainLeaf", """
        Esta nota muestra lo que sabe hacer PlainLeaf, usándolo. Tiene un **candado**, para no modificarla por error: para hacer pruebas, usa [[Nota nueva]].

        > ¿Ya no la necesitas? Clic derecho sobre la nota en la lista, **Eliminar**: el botón **?** de abajo a la derecha la recupera. Para modificarla, haz clic en el candado junto al título.

        # Escribir

        Selecciona una palabra y usa la barra de arriba, o las teclas:

        - **negrita** con Ctrl+B
        - *cursiva* con Ctrl+I
        - ==resaltado== con Ctrl+H, también en ==🟢verde==, ==🔵azul==, ==🔴rosa== y ==🟣violeta==
        - ~~tachado~~ desde la barra
        - `código` con Ctrl+E

        Para todo lo demás, escribe **/** en una línea vacía: se abre un menú con títulos, listas, tablas, imágenes y la fecha de hoy.

        ## Listas y tareas

        - [x] Abrir PlainLeaf
        - [ ] Marcar una tarea como hecha, con un clic en su casilla
        - [ ] Probar la nota rápida

        1. Tab lleva la línea un nivel más adentro
            - como esta
        2. Mayús+Tab la devuelve hacia fuera

        ## Tablas

        | Compra | Cantidad | Precio |
        | --- | :---: | ---: |
        | Pan | 1 | 2,50 € |
        | Manzanas | 6 | **3,00 €** |

        Tab pasa a la celda de la derecha, Intro a la de abajo. Los botones debajo de la tabla añaden filas y columnas. Las celdas copiadas de Excel siguen siendo una tabla.

        ## Código

        ```python
        # El lenguaje se elige en la etiqueta de arriba
        precio = 2.50
        print("Total:", precio * 4)
        ```

        ## Imágenes

        Pega una imagen con Ctrl+V o arrastra aquí su archivo. Con el clic derecho cambias su tamaño.

        # Enlazar y encontrar

        - Escribe `[[` para enlazar otra nota, como [[Nota nueva]]: un clic la abre.
        - Ctrl+K crea un enlace a una página web, como [PlainLeaf en GitHub](https://github.com/giongy/PlainLeaf).
        - Una etiqueta como #ejemplo aparece en la barra de la izquierda: un clic muestra las notas que la tienen.
        - Ctrl+F busca en las notas de todos los archivos.

        # Poner orden

        - Arrastra notas y carpetas para ordenarlas. Una carpeta arrastrada sobre otra pasa a ser su subcarpeta.
        - La **estrella** junto al título añade la nota a favoritos, el **candado** la bloquea.
        - Con el clic derecho sobre una nota puedes moverla, archivarla o eliminarla. Las notas eliminadas se quedan en la papelera hasta que la vacíes.

        # Archivos, impresión y copias

        - Todas las notas están en **un solo archivo** Markdown, que también se abre con el Bloc de notas. Se guardan solas.
        - El botón **+** de abajo a la izquierda crea o abre otro archivo: cada archivo tiene su pestaña.
        - Los botones junto al título exportan la nota a PDF o la imprimen. El que está debajo del + exporta todas las notas, a PDF o HTML.
        - Con el archivo en OneDrive tienes tus notas en tus otros PC. Si la misma nota cambia en dos PC, se guardan las dos versiones.
        - Una copia de seguridad al día: su carpeta se abre desde la configuración.

        # Teclas

        | Teclas | Qué hacen |
        | --- | --- |
        | Ctrl+Alt+N | nota rápida, desde cualquier programa |
        | Ctrl+Alt+M | abre PlainLeaf, desde cualquier programa |
        | Ctrl+N | nota nueva |
        | Ctrl+Mayús+N | carpeta nueva |
        | Ctrl+F | buscar |
        | Ctrl+P | imprimir la nota |
        | Ctrl+Mayús+V | pegar solo el texto |
        | Ctrl+Z | deshacer |

        ---

        Las dos primeras funcionan mientras la aplicación está abierta: para tenerlas siempre listas, elige en la **configuración** dejarla junto al reloj. Ahí también se cambian las teclas, el tema y el idioma.
        """);
}
