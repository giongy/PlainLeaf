using System.Globalization;

namespace PlainLeaf;

/// <summary>
/// The texts of the interface. The code names each one by its Italian wording: L.T("Annulla").
/// The tests check that every text used in the sources is in the table, in all the languages.
/// </summary>
public static class L
{
    public static readonly string[] Codes = ["it", "en", "fr", "es"];
    public static readonly string[] Names = ["Italiano", "English", "Français", "Español"];
    static readonly string[] Cultures = ["it-IT", "en-US", "fr-FR", "es-ES"];
    static int _language;

    public static string Code => Codes[_language];
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Cultures[_language]);

    /// <summary>"auto" follows Windows, in English when Windows speaks another language.</summary>
    public static void Use(string code)
    {
        if (!Codes.Contains(code)) code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _language = Array.IndexOf(Codes, code) is >= 0 and var i ? i : 1;
    }

    public static string T(string italian) => _language > 0 && Texts.TryGetValue(italian, out var t) ? t[_language - 1] : italian;
    public static string T(string italian, params object[] values) => string.Format(T(italian), values);

    /// <summary>The button of a dialog; the "Annulla" of the table is the undo.</summary>
    public static string Cancel => _language switch { 1 => "Cancel", 2 => "Annuler", 3 => "Cancelar", _ => "Annulla" };

    /// <summary>Italian → English, French, Spanish.</summary>
    public static readonly Dictionary<string, string[]> Texts = new()
    {
        // ---- general
        ["Annulla"] = ["Undo", "Annuler", "Deshacer"],
        ["Apri"] = ["Open", "Ouvrir", "Abrir"],
        ["Esci"] = ["Exit", "Quitter", "Salir"],
        ["Senza titolo"] = ["Untitled", "Sans titre", "Sin título"],
        ["Senza cartella"] = ["No folder", "Sans dossier", "Sin carpeta"],
        ["Appunti"] = ["Notes", "Notes", "Notas"],
        ["Nuova nota"] = ["New note", "Nouvelle note", "Nota nueva"],
        ["Nuova cartella"] = ["New folder", "Nouveau dossier", "Carpeta nueva"],
        ["Nuova sottocartella"] = ["New subfolder", "Nouveau sous-dossier", "Subcarpeta nueva"],
        ["Allarga i file"] = ["Widen the files", "Élargir les fichiers", "Ampliar los archivos"],
        ["Restringi i file"] = ["Narrow the files", "Réduire les fichiers", "Reducir los archivos"],
        ["Allarga le cartelle"] = ["Widen the folders", "Élargir les dossiers", "Ampliar las carpetas"],
        ["Restringi le cartelle"] = ["Narrow the folders", "Réduire les dossiers", "Reducir las carpetas"],
        ["Cartelle"] = ["Folders", "Dossiers", "Carpetas"],
        ["Note"] = ["Notes", "Notes", "Notas"],
        ["Chiudi la ricerca e torna alle note"] = ["Close the search and go back to the notes", "Fermer la recherche et revenir aux notes", "Cerrar la búsqueda y volver a las notas"],
        ["Risultati"] = ["Results", "Résultats", "Resultados"],
        ["Primo livello"] = ["First level", "Premier niveau", "Primer nivel"],
        ["Rinomina file"] = ["Rename file", "Renommer le fichier", "Cambiar nombre del archivo"],
        ["Questo nome contiene segni che Windows non accetta."] = ["This name has characters that Windows does not accept.", "Ce nom contient des caractères que Windows n'accepte pas.", "Este nombre tiene signos que Windows no acepta."],
        ["“{0}” esiste già."] = ["“{0}” already exists.", "« {0} » existe déjà.", "«{0}» ya existe."],
        ["File delle note rapide"] = ["File for quick notes", "Fichier des notes rapides", "Archivo de las notas rápidas"],
        ["Quello aperto"] = ["The open one", "Celui qui est ouvert", "El que esté abierto"],
        ["Le note rapide vanno sempre qui, qualunque file sia aperto"] = ["Quick notes always go here, whichever file is open", "Les notes rapides vont toujours ici, quel que soit le fichier ouvert", "Las notas rápidas van siempre aquí, sea cual sea el archivo abierto"],
        ["Non trovo “{0}”: la nota va in “{1}”"] = ["“{0}” not found: the note goes to “{1}”", "« {0} » introuvable : la note va dans « {1} »", "No encuentro «{0}»: la nota va a «{1}»"],
        ["Rinomina cartella"] = ["Rename folder", "Renommer le dossier", "Cambiar nombre de la carpeta"],
        ["Crea"] = ["Create", "Créer", "Crear"],
        ["Rinomina"] = ["Rename", "Renommer", "Cambiar nombre"],
        ["Elimina"] = ["Delete", "Supprimer", "Eliminar"],
        ["Canc"] = ["Del", "Suppr", "Supr"],
        ["Sposta in"] = ["Move to", "Déplacer vers", "Mover a"],
        ["Altro file"] = ["Another file", "Autre fichier", "Otro archivo"],
        ["{0} (nuova cartella)"] = ["{0} (new folder)", "{0} (nouveau dossier)", "{0} (carpeta nueva)"],
        ["Nota “{0}” spostata in {1}."] = ["Note “{0}” moved to {1}.", "Note « {0} » déplacée vers {1}.", "Nota «{0}» movida a {1}."],
        ["Cartella “{0}” spostata in {1}."] = ["Folder “{0}” moved to {1}.", "Dossier « {0} » déplacé vers {1}.", "Carpeta «{0}» movida a {1}."],
        ["Collegamenti tra note interrotti: {0}."] = ["Broken links between notes: {0}.", "Liens entre notes rompus : {0}.", "Enlaces entre notas rotos: {0}."],
        ["Nell'altro file è rimasta una copia, perché lì era già stata modificata."] = ["A copy stayed in the other file, because it had already been changed there.", "Une copie est restée dans l'autre fichier, car elle y avait déjà été modifiée.", "Ha quedado una copia en el otro archivo, porque allí ya se había modificado."],
        ["Windows lo ha disattivato. Riattivalo da Impostazioni di Windows → App → Avvio."] = ["Windows has turned it off. Turn it back on in Windows Settings → Apps → Startup.", "Windows l'a désactivé. Réactivez-le dans Paramètres de Windows → Applications → Démarrage.", "Windows lo ha desactivado. Vuelve a activarlo en Configuración de Windows → Aplicaciones → Inicio."],
        ["Avvia con Windows"] = ["Start with Windows", "Lancer avec Windows", "Iniciar con Windows"],

        // ---- main window
        ["Impostazioni"] = ["Settings", "Paramètres", "Configuración"],
        ["Nuova nota (Ctrl+N)"] = ["New note (Ctrl+N)", "Nouvelle note (Ctrl+N)", "Nota nueva (Ctrl+N)"],
        ["Nuova cartella (Ctrl+Shift+N)"] = ["New folder (Ctrl+Shift+N)", "Nouveau dossier (Ctrl+Maj+N)", "Carpeta nueva (Ctrl+Mayús+N)"],
        ["Cerca"] = ["Search", "Rechercher", "Buscar"],
        ["Cerca nelle note di tutti i file"] = ["Search the notes of all the files", "Rechercher dans les notes de tous les fichiers", "Buscar en las notas de todos los archivos"],
        ["Svuota la ricerca (Esc)"] = ["Clear the search (Esc)", "Effacer la recherche (Échap)", "Borrar la búsqueda (Esc)"],
        ["Cerca in tutti i file (Ctrl+F)"] = ["Search all the files (Ctrl+F)", "Rechercher dans tous les fichiers (Ctrl+F)", "Buscar en todos los archivos (Ctrl+F)"],
        ["Chiudi avviso"] = ["Close message", "Fermer le message", "Cerrar aviso"],
        ["Titolo della nota"] = ["Note title", "Titre de la note", "Título de la nota"],
        ["Testo della nota"] = ["Note text", "Texte de la note", "Texto de la nota"],
        ["Scrivi qui, oppure / per il menu"] = ["Write here, or / for the menu", "Écrivez ici, ou / pour le menu", "Escribe aquí, o / para el menú"],
        ["Scegli una nota oppure premi Ctrl+N per crearne una"] = ["Choose a note or press Ctrl+N to create one", "Choisissez une note ou appuyez sur Ctrl+N pour en créer une", "Elige una nota o pulsa Ctrl+N para crear una"],
        ["La nota “{0}” non esiste."] = ["The note “{0}” does not exist.", "La note « {0} » n'existe pas.", "La nota «{0}» no existe."],
        ["Creala"] = ["Create it", "La créer", "Crearla"],
        ["Nota “{0}” eliminata."] = ["Note “{0}” deleted.", "Note « {0} » supprimée.", "Nota «{0}» eliminada."],
        ["Cartella “{0}” eliminata ({1} note)."] = ["Folder “{0}” deleted (notes: {1}).", "Dossier « {0} » supprimé (notes : {1}).", "Carpeta «{0}» eliminada (notas: {1})."],

        // ---- side bar
        ["Tutte"] = ["All", "Toutes", "Todas"],
        ["Tutte le note"] = ["All notes", "Toutes les notes", "Todas las notas"],
        ["Preferiti"] = ["Favorites", "Favoris", "Favoritos"],
        ["Archivio"] = ["Archive", "Archives", "Archivo"],
        ["Cestino"] = ["Trash", "Corbeille", "Papelera"],
        ["Archivia"] = ["Archive", "Archiver", "Archivar"],
        ["Ripristina"] = ["Restore", "Restaurer", "Restaurar"],
        ["Elimina per sempre"] = ["Delete forever", "Supprimer définitivement", "Eliminar para siempre"],
        ["Aggiungi ai preferiti"] = ["Add to favorites", "Ajouter aux favoris", "Añadir a favoritos"],
        ["Togli dai preferiti"] = ["Remove from favorites", "Retirer des favoris", "Quitar de favoritos"],
        ["Metti il lucchetto"] = ["Lock", "Verrouiller", "Bloquear"],
        ["Togli il lucchetto"] = ["Unlock", "Déverrouiller", "Desbloquear"],
        ["Lucchetto"] = ["Padlock", "Cadenas", "Candado"],
        ["Blocca la nota, per non modificarla per sbaglio"] = ["Lock the note, so it is not changed by mistake", "Verrouiller la note, pour ne pas la modifier par erreur", "Bloquear la nota, para no modificarla por error"],
        ["Nota bloccata: clic per togliere il lucchetto"] = ["Locked note: click to unlock", "Note verrouillée : cliquez pour déverrouiller", "Nota bloqueada: clic para desbloquear"],
        ["Questa nota è bloccata."] = ["This note is locked.", "Cette note est verrouillée.", "Esta nota está bloqueada."],
        ["Vuoi modificare questa nota?"] = ["Do you want to edit this note?", "Voulez-vous modifier cette note ?", "¿Quieres modificar esta nota?"],
        ["“{0}” è bloccata. Togliendo il lucchetto si potrà modificare."] = ["“{0}” is locked. Unlock it to make changes.", "« {0} » est verrouillée. Déverrouillez-la pour la modifier.", "“{0}” está bloqueada. Desbloquéala para modificarla."],
        ["Eliminare una nota bloccata?"] = ["Delete a locked note?", "Supprimer une note verrouillée ?", "¿Eliminar una nota bloqueada?"],
        ["Eliminare anche le note bloccate?"] = ["Delete the locked notes too?", "Supprimer aussi les notes verrouillées ?", "¿Eliminar también las notas bloqueadas?"],
        ["“{0}” ha il lucchetto."] = ["“{0}” is locked.", "« {0} » est verrouillée.", "“{0}” está bloqueada."],
        ["Nella cartella ce ne sono {0}."] = ["There are {0} in the folder.", "Il y en a {0} dans le dossier.", "Hay {0} en la carpeta."],
        ["Svuota il cestino"] = ["Empty the trash", "Vider la corbeille", "Vaciar la papelera"],
        ["Svuotare il cestino?"] = ["Empty the trash?", "Vider la corbeille ?", "¿Vaciar la papelera?"],
        ["Note da eliminare per sempre: {0}. Non si potrà annullare."] = ["Notes to delete forever: {0}. This cannot be undone.", "Notes à supprimer définitivement : {0}. Cette action est irréversible.", "Notas que se eliminarán para siempre: {0}. No se podrá deshacer."],

        // ---- notes file
        ["Nuovo file…"] = ["New file…", "Nouveau fichier…", "Archivo nuevo…"],
        ["File aperto"] = ["This file", "Fichier ouvert", "Archivo abierto"],
        ["File recenti"] = ["Recent files", "Fichiers récents", "Archivos recientes"],
        ["Togli dall'elenco"] = ["Remove from the list", "Retirer de la liste", "Quitar de la lista"],
        ["Il file non viene cancellato"] = ["The file is not deleted", "Le fichier n'est pas supprimé", "El archivo no se elimina"],
        ["È il file aperto: per toglierlo aprine prima un altro"] = ["This file is open: to remove it, open another one first", "Ce fichier est ouvert : pour le retirer, ouvrez-en d'abord un autre", "Es el archivo abierto: para quitarlo, abre antes otro"],
        ["Apri file…"] = ["Open file…", "Ouvrir un fichier…", "Abrir archivo…"],
        ["Copia altrove…"] = ["Copy elsewhere…", "Copier ailleurs…", "Copiar a otro lugar…"],
        ["Copia note e immagini in un altro posto e continua da lì"] = ["Copies notes and pictures to another place and goes on from there", "Copie les notes et les images ailleurs et continue à partir de là", "Copia las notas y las imágenes a otro lugar y sigue desde allí"],
        ["Mostra nella cartella"] = ["Show in folder", "Afficher dans le dossier", "Mostrar en la carpeta"],
        ["Esporta tutto in PDF…"] = ["Export everything to PDF…", "Tout exporter en PDF…", "Exportar todo a PDF…"],
        ["Esporta tutto in HTML…"] = ["Export everything to HTML…", "Tout exporter en HTML…", "Exportar todo a HTML…"],
        ["Una sola pagina con tutte le note e le immagini, da aprire in qualsiasi browser"] = ["A single page with all the notes and pictures, for any browser", "Une seule page avec toutes les notes et images, pour n'importe quel navigateur", "Una sola página con todas las notas e imágenes, para cualquier navegador"],
        ["Esporta in PDF…"] = ["Export to PDF…", "Exporter en PDF…", "Exportar a PDF…"],
        ["Esporta la nota in PDF"] = ["Export the note to PDF", "Exporter la note en PDF", "Exportar la nota a PDF"],
        ["Stampa…"] = ["Print…", "Imprimer…", "Imprimir…"],
        ["Stampa la nota (Ctrl+P)"] = ["Print the note (Ctrl+P)", "Imprimer la note (Ctrl+P)", "Imprimir la nota (Ctrl+P)"],
        ["Esporto la nota…"] = ["Exporting the note…", "Exportation de la note…", "Exportando la nota…"],
        ["Stampa non riuscita: {0}"] = ["Printing failed: {0}", "Échec de l'impression : {0}", "No se ha podido imprimir: {0}"],
        ["serve Microsoft Edge."] = ["Microsoft Edge is needed.", "Microsoft Edge est nécessaire.", "se necesita Microsoft Edge."],
        ["la finestra di stampa non si è aperta."] = ["the print window did not open.", "la fenêtre d'impression ne s'est pas ouverte.", "la ventana de impresión no se ha abierto."],
        ["stampa la nota aperta"] = ["prints the open note", "imprime la note ouverte", "imprime la nota abierta"],
        ["Esporta tutti i file in PDF…"] = ["Export all files to PDF…", "Exporter tous les fichiers en PDF…", "Exportar todos los archivos a PDF…"],
        ["Esporta tutti i file in HTML…"] = ["Export all files to HTML…", "Exporter tous les fichiers en HTML…", "Exportar todos los archivos a HTML…"],
        ["Un solo documento, con un capitolo per ogni linguetta"] = ["A single document, with a chapter for each tab", "Un seul document, avec un chapitre par onglet", "Un solo documento, con un capítulo por pestaña"],
        ["Mancano questi file, che non riesco a leggere: {0}."] = ["These files are missing, because they cannot be read: {0}.", "Ces fichiers manquent, car ils sont illisibles : {0}.", "Faltan estos archivos, que no se pueden leer: {0}."],
        ["Esporto le note…"] = ["Exporting the notes…", "Exportation des notes…", "Exportando las notas…"],
        ["Esportato: {0}"] = ["Exported: {0}", "Exporté : {0}", "Exportado: {0}"],
        ["Esportazione non riuscita: {0}"] = ["Export failed: {0}", "Échec de l'exportation : {0}", "No se ha podido exportar: {0}"],
        ["per il PDF serve Microsoft Edge. Esporta in HTML e stampa la pagina in PDF."] = ["the PDF needs Microsoft Edge. Export to HTML and print the page to PDF.", "le PDF nécessite Microsoft Edge. Exportez en HTML et imprimez la page en PDF.", "el PDF necesita Microsoft Edge. Exporta a HTML e imprime la página en PDF."],
        ["Edge non ha creato il PDF. Esporta in HTML e stampa la pagina in PDF."] = ["Edge did not create the PDF. Export to HTML and print the page to PDF.", "Edge n'a pas créé le PDF. Exportez en HTML et imprimez la page en PDF.", "Edge no ha creado el PDF. Exporta a HTML e imprime la página en PDF."],
        ["Nuovo file di note"] = ["New notes file", "Nouveau fichier de notes", "Archivo de notas nuevo"],
        ["Nuove note"] = ["New notes", "Nouvelles notes", "Notas nuevas"],
        ["Apri un file di note"] = ["Open a notes file", "Ouvrir un fichier de notes", "Abrir un archivo de notas"],
        ["Copia le note in un altro posto"] = ["Copy the notes to another place", "Copier les notes ailleurs", "Copiar las notas a otro lugar"],
        ["Non trovo più questo file:"] = ["This file can no longer be found:", "Ce fichier est introuvable :", "Ya no se encuentra este archivo:"],
        ["Lo apro così com'è, senza sovrascriverlo?"] = ["Open it as it is, without overwriting it?", "L'ouvrir tel quel, sans l'écraser ?", "¿Abrirlo tal como está, sin sobrescribirlo?"],
        ["Non trovo il file delle note: {0}. Se è su OneDrive, forse non è ancora sincronizzato."] = ["The notes file cannot be found: {0}. If it is on OneDrive, it may not be synced yet.", "Le fichier des notes est introuvable : {0}. S'il est sur OneDrive, il n'est peut-être pas encore synchronisé.", "No se encuentra el archivo de notas: {0}. Si está en OneDrive, quizá aún no se ha sincronizado."],
        ["Scegli file…"] = ["Choose file…", "Choisir un fichier…", "Elegir archivo…"],
        ["Crealo"] = ["Create it", "Le créer", "Crearlo"],
        ["conflitto"] = ["conflict", "conflit", "conflicto"],
        ["Una nota era stata modificata anche su un altro dispositivo: ho tenuto entrambe le versioni (cerca “{0}”)."] = ["A note had also been changed on another device: both versions have been kept (search for “{0}”).", "Une note avait aussi été modifiée sur un autre appareil : les deux versions ont été conservées (cherchez « {0} »).", "Una nota también se había modificado en otro dispositivo: se han guardado las dos versiones (busca «{0}»)."],
        ["C'è un'altra copia delle note, forse creata da OneDrive: {0}. La unisco? Le note diverse vengono tenute entrambe e la copia va nel Cestino."] = ["There is another copy of the notes, perhaps made by OneDrive: {0}. Merge it? Where notes differ both are kept, and the copy goes to the Recycle Bin.", "Il existe une autre copie des notes, peut-être créée par OneDrive : {0}. La fusionner ? Si des notes diffèrent, les deux sont conservées, et la copie va dans la Corbeille.", "Hay otra copia de las notas, quizá creada por OneDrive: {0}. ¿Combinarla? Si hay notas distintas se guardan ambas, y la copia va a la Papelera."],
        ["Unisci"] = ["Merge", "Fusionner", "Combinar"],
        ["Non riesco a salvare, riprovo tra poco: {0}"] = ["Cannot save, trying again shortly: {0}", "Enregistrement impossible, nouvel essai dans un instant : {0}", "No se puede guardar, se volverá a intentar enseguida: {0}"],
        ["Uscire senza salvare?"] = ["Exit without saving?", "Quitter sans enregistrer ?", "¿Salir sin guardar?"],
        ["Non riesco a salvare le ultime modifiche: uscendo si perdono."] = ["The latest changes cannot be saved: if you exit, they are lost.", "Impossible d'enregistrer les dernières modifications : elles seront perdues si vous quittez.", "No se pueden guardar los últimos cambios: si sales, se pierden."],
        ["Si è verificato un errore, ma le note sono state salvate."] = ["An error occurred, but the notes have been saved.", "Une erreur s'est produite, mais les notes ont été enregistrées.", "Se ha producido un error, pero las notas se han guardado."],
        ["Scorciatoia già usata da un altro programma: {0}. Puoi cambiarla nelle impostazioni."] = ["Shortcut already used by another program: {0}. You can change it in the settings.", "Raccourci déjà utilisé par un autre programme : {0}. Vous pouvez le changer dans les paramètres.", "Otro programa ya usa este atajo: {0}. Puedes cambiarlo en la configuración."],

        // ---- settings
        ["Scorciatoie e nota rapida"] = ["Shortcuts and quick note", "Raccourcis et note rapide", "Atajos y nota rápida"],
        ["Nota rapida"] = ["Quick note", "Note rapide", "Nota rápida"],
        ["Apri PlainLeaf"] = ["Open PlainLeaf", "Ouvrir PlainLeaf", "Abrir PlainLeaf"],
        ["Funziona in tutto Windows. Clicca e premi la nuova combinazione; Canc per disattivarla."] = ["Works anywhere in Windows. Click and press the new keys; Delete to turn it off.", "Fonctionne partout dans Windows. Cliquez et appuyez sur la nouvelle combinaison ; Suppr pour la désactiver.", "Funciona en todo Windows. Haz clic y pulsa la nueva combinación; Supr para desactivarla."],
        ["Serve Ctrl, Alt o Win"] = ["Needs Ctrl, Alt or Win", "Il faut Ctrl, Alt ou Win", "Falta Ctrl, Alt o Win"],
        ["Già usata"] = ["Already in use", "Déjà utilisé", "Ya está en uso"],
        ["Cartella delle note rapide"] = ["Folder for quick notes", "Dossier des notes rapides", "Carpeta de las notas rápidas"],
        ["Proposta a ogni nota rapida; lì puoi sceglierne un'altra"] = ["Suggested for every quick note; you can pick another one there", "Proposé à chaque note rapide ; vous pouvez y en choisir un autre", "Se propone en cada nota rápida; ahí puedes elegir otra"],
        ["Aspetto"] = ["Appearance", "Apparence", "Aspecto"],
        ["Tema"] = ["Theme", "Thème", "Tema"],
        ["Lingua"] = ["Language", "Langue", "Idioma"],
        ["Avvio e chiusura"] = ["Starting and closing", "Démarrage et fermeture", "Inicio y cierre"],
        ["Quando chiudo la finestra, resta attivo vicino all'orologio"] = ["When I close the window, keep running next to the clock", "Quand je ferme la fenêtre, rester actif près de l'horloge", "Al cerrar la ventana, seguir activo junto al reloj"],
        ["Così le scorciatoie, come la nota rapida, funzionano sempre"] = ["So the shortcuts, such as the quick note, always work", "Ainsi les raccourcis, comme la note rapide, fonctionnent toujours", "Así los atajos, como la nota rápida, funcionan siempre"],
        ["Avvia con Windows, nascosto vicino all'orologio"] = ["Start with Windows, hidden next to the clock", "Lancer avec Windows, masqué près de l'horloge", "Iniciar con Windows, oculto junto al reloj"],
        ["Fatto"] = ["Done", "Fait", "Hecho"],
        ["Collegamento sul desktop"] = ["Desktop shortcut", "Raccourci sur le bureau", "Acceso directo en el escritorio"],
        ["Windows non ha permesso di creare il collegamento sul desktop."] = ["Windows did not allow creating the desktop shortcut.", "Windows n'a pas permis de créer le raccourci sur le bureau.", "Windows no ha permitido crear el acceso directo en el escritorio."],
        ["Copie di sicurezza"] = ["Backup copies", "Copies de sauvegarde", "Copias de seguridad"],
        ["Una al giorno per ogni file, le ultime 30"] = ["One a day for each file, the last 30", "Une par jour pour chaque fichier, les 30 dernières", "Una al día por archivo, las últimas 30"],
        ["Apri la cartella"] = ["Open the folder", "Ouvrir le dossier", "Abrir la carpeta"],
        ["Per riavere una nota com'era: apri la copia di quel giorno e copia il testo che ti serve"] = ["To get a note back as it was: open the copy of that day and copy the text you need", "Pour retrouver une note telle qu'elle était : ouvrez la copie de ce jour-là et copiez le texte voulu", "Para recuperar una nota como estaba: abre la copia de ese día y copia el texto que necesites"],
        ["auto"] = ["auto", "auto", "auto"],
        ["chiaro"] = ["light", "clair", "claro"],
        ["carta"] = ["paper", "papier", "papel"],
        ["Righe sul foglio"] = ["Lines on the sheet", "Lignes sur la feuille", "Líneas en la hoja"],
        ["neutro"] = ["neutral", "neutre", "neutro"],
        ["menta"] = ["mint", "menthe", "menta"],
        ["scuro"] = ["dark", "sombre", "oscuro"],
        ["grafite"] = ["graphite", "graphite", "grafito"],

        // ---- quick note
        ["Cartella: scegline una o scrivi un nome nuovo"] = ["Folder: choose one or type a new name", "Dossier : choisissez-en un ou tapez un nouveau nom", "Carpeta: elige una o escribe un nombre nuevo"],
        ["Ctrl+Invio salva  ·  Esc chiude"] = ["Ctrl+Enter saves  ·  Esc closes", "Ctrl+Entrée enregistre  ·  Échap ferme", "Ctrl+Intro guarda  ·  Esc cierra"],
        ["Cartella"] = ["Folder", "Dossier", "Carpeta"],
        ["Nota rapida: la prima riga è il titolo"] = ["Quick note: the first line is the title", "Note rapide : la première ligne est le titre", "Nota rápida: la primera línea es el título"],
        ["Nota del {0}"] = ["Note of {0}", "Note du {0}", "Nota del {0}"],
        ["File delle note non trovato: non posso salvare"] = ["Notes file not found: cannot save", "Fichier des notes introuvable : enregistrement impossible", "No se encuentra el archivo de notas: no se puede guardar"],

        // ---- formatting
        ["Mostra il testo Markdown, con tutti i suoi segni"] = ["Shows the plain Markdown, with all its signs", "Affiche le texte Markdown, avec tous ses signes", "Muestra el texto Markdown, con todos sus signos"],
        ["Titolo"] = ["Heading", "Titre", "Título"],
        ["Titolo {0}"] = ["Heading {0}", "Titre {0}", "Título {0}"],
        ["Titolo o testo normale"] = ["Heading or plain text", "Titre ou texte normal", "Título o texto normal"],
        ["Testo normale"] = ["Plain text", "Texte normal", "Texto normal"],
        ["Testo"] = ["Text", "Texte", "Texto"],
        ["Elenco"] = ["List", "Liste", "Lista"],
        ["Elenco puntato"] = ["Bulleted list", "Liste à puces", "Lista con viñetas"],
        ["Elenco numerato"] = ["Numbered list", "Liste numérotée", "Lista numerada"],
        ["Cose da fare"] = ["To-do list", "Liste de tâches", "Lista de tareas"],
        ["Citazione"] = ["Quote", "Citation", "Cita"],
        ["Grassetto"] = ["Bold", "Gras", "Negrita"],
        ["Grassetto (Ctrl+B)"] = ["Bold (Ctrl+B)", "Gras (Ctrl+B)", "Negrita (Ctrl+B)"],
        ["Corsivo"] = ["Italic", "Italique", "Cursiva"],
        ["Corsivo (Ctrl+I)"] = ["Italic (Ctrl+I)", "Italique (Ctrl+I)", "Cursiva (Ctrl+I)"],
        ["Barrato"] = ["Strikethrough", "Barré", "Tachado"],
        ["Colore dell'evidenziatore"] = ["Highlighter colour", "Couleur du surligneur", "Color del resaltador"],
        ["Togli evidenziazione"] = ["Remove highlight", "Enlever le surlignage", "Quitar el resaltado"],
        ["Modifica link…"] = ["Edit link…", "Modifier le lien…", "Editar enlace…"],
        ["Togli link"] = ["Remove link", "Enlever le lien", "Quitar el enlace"],
        ["Indirizzo"] = ["Address", "Adresse", "Dirección"],
        ["Giallo"] = ["Yellow", "Jaune", "Amarillo"],
        ["Verde"] = ["Green", "Vert", "Verde"],
        ["Azzurro"] = ["Blue", "Bleu", "Azul"],
        ["Rosa"] = ["Pink", "Rose", "Rosa"],
        ["Viola"] = ["Violet", "Violet", "Violeta"],
        ["Evidenzia"] = ["Highlight", "Surligner", "Resaltar"],
        ["Evidenzia (Ctrl+H)"] = ["Highlight (Ctrl+H)", "Surligner (Ctrl+H)", "Resaltar (Ctrl+H)"],
        ["Codice"] = ["Code", "Code", "Código"],
        ["Codice (Ctrl+E); con più righe selezionate, un blocco"] = ["Code (Ctrl+E); a block, when several lines are selected", "Code (Ctrl+E) ; un bloc, si plusieurs lignes sont sélectionnées", "Código (Ctrl+E); un bloque, si hay varias líneas seleccionadas"],
        ["Link"] = ["Link", "Lien", "Enlace"],
        ["Link (Ctrl+K)"] = ["Link (Ctrl+K)", "Lien (Ctrl+K)", "Enlace (Ctrl+K)"],
        ["Tabella"] = ["Table", "Tableau", "Tabla"],
        ["Inserisci tabella"] = ["Insert table", "Insérer un tableau", "Insertar tabla"],
        ["Pulisci formattazione"] = ["Clear formatting", "Effacer la mise en forme", "Borrar formato"],
        ["Scegli la dimensione"] = ["Choose the size", "Choisissez la taille", "Elige el tamaño"],
        ["{0} colonne × {1} righe"] = ["{0} columns × {1} rows", "{0} colonnes × {1} lignes", "{0} columnas × {1} filas"],
        ["Taglia"] = ["Cut", "Couper", "Cortar"],
        ["Copia"] = ["Copy", "Copier", "Copiar"],
        ["Incolla"] = ["Paste", "Coller", "Pegar"],
        ["Linguaggio"] = ["Language of the code", "Langage", "Lenguaje"],
        ["Scegli il linguaggio, per i colori"] = ["Choose the language, for the colors", "Choisir le langage, pour les couleurs", "Elige el lenguaje, para los colores"],
        ["Testo semplice"] = ["Plain text", "Texte brut", "Texto sin formato"],
        ["Copia il codice"] = ["Copy the code", "Copier le code", "Copiar el código"],
        ["Allinea la colonna a sinistra"] = ["Align the column to the left", "Aligner la colonne à gauche", "Alinear la columna a la izquierda"],
        ["Centra la colonna"] = ["Center the column", "Centrer la colonne", "Centrar la columna"],
        ["Allinea la colonna a destra"] = ["Align the column to the right", "Aligner la colonne à droite", "Alinear la columna a la derecha"],
        ["Incolla solo testo"] = ["Paste text only", "Coller le texte seul", "Pegar solo texto"],
        ["Colonna {0}"] = ["Column {0}", "Colonne {0}", "Columna {0}"],

        // ---- "/" menu: names, and words that find them
        ["Immagine"] = ["Picture", "Image", "Imagen"],
        ["Link a una nota (Ctrl+Shift+K)"] = ["Link to a note (Ctrl+Shift+K)", "Lien vers une note (Ctrl+Maj+K)", "Enlace a una nota (Ctrl+Mayús+K)"],
        ["Link a una nota"] = ["Link to a note", "Lien vers une note", "Enlace a una nota"],
        ["Blocco di codice"] = ["Code block", "Bloc de code", "Bloque de código"],
        ["Linea divisoria"] = ["Divider", "Ligne de séparation", "Línea divisoria"],
        ["Data di oggi"] = ["Today's date", "Date du jour", "Fecha de hoy"],
        ["h1 • titolo • grande"] = ["h1 • title • large", "h1 • titre • grand", "h1 • título • grande"],
        ["h2 • titolo • sezione"] = ["h2 • title • section", "h2 • titre • section", "h2 • título • sección"],
        ["h3 • titolo • paragrafo"] = ["h3 • title • paragraph", "h3 • titre • paragraphe", "h3 • título • párrafo"],
        ["lista • punti • ul"] = ["bullets • points • ul", "points • puces • ul", "puntos • viñetas • ul"],
        ["lista • numeri • ol"] = ["list • numbers • ol", "liste • numéros • ol", "lista • números • ol"],
        ["todo • attività • casella • spunta"] = ["todo • tasks • checkbox", "todo • tâches • case à cocher", "todo • tareas • casilla"],
        ["table • griglia • righe • colonne"] = ["grid • rows • columns", "table • grille • lignes • colonnes", "table • cuadrícula • filas • columnas"],
        ["foto • figura • screenshot"] = ["photo • image • screenshot", "photo • figure • capture", "foto • figura • captura"],
        ["collegamento • wikilink"] = ["reference • wikilink", "liaison • wikilink", "vínculo • wikilink"],
        ["quote • nota"] = ["blockquote • remark", "quote • remarque", "quote • comentario"],
        ["code • snippet"] = ["source • snippet", "code • snippet", "code • snippet"],
        ["separatore • hr"] = ["separator • line • hr", "séparateur • hr", "separador • hr"],
        ["oggi • giorno • date"] = ["today • day", "aujourd'hui • jour", "hoy • día • date"],
        ["dddd d MMMM yyyy"] = ["dddd, MMMM d, yyyy", "dddd d MMMM yyyy", "dddd, d 'de' MMMM 'de' yyyy"],

        // ---- tables
        ["+ riga"] = ["+ row", "+ ligne", "+ fila"],
        ["+ colonna"] = ["+ column", "+ colonne", "+ columna"],
        ["− riga"] = ["− row", "− ligne", "− fila"],
        ["− colonna"] = ["− column", "− colonne", "− columna"],
        ["In una tabella non si può: Markdown ammette solo grassetto, colori e simili"] = ["Not available in a table: Markdown only allows bold, colours and the like", "Impossible dans un tableau : Markdown n'admet que gras, couleurs et similaires", "No disponible en una tabla: Markdown solo admite negrita, colores y similares"],
        ["Seleziona tutto"] = ["Select all", "Tout sélectionner", "Seleccionar todo"],
        ["Tutte le celle (Ctrl+A due volte). Per alcune, trascina il mouse"] = ["All the cells (Ctrl+A twice). For some of them, drag the mouse", "Toutes les cellules (Ctrl+A deux fois). Pour quelques-unes, faites glisser la souris", "Todas las celdas (Ctrl+A dos veces). Para algunas, arrastra el ratón"],
        ["Elimina tabella"] = ["Delete table", "Supprimer le tableau", "Eliminar tabla"],
        ["Aggiunge una riga sotto quella attiva"] = ["Adds a row below the current one", "Ajoute une ligne sous la ligne active", "Añade una fila debajo de la actual"],
        ["Aggiunge una colonna a destra di quella attiva"] = ["Adds a column to the right of the current one", "Ajoute une colonne à droite de la colonne active", "Añade una columna a la derecha de la actual"],
        ["Elimina la riga attiva"] = ["Deletes the current row", "Supprime la ligne active", "Elimina la fila actual"],
        ["Elimina la colonna attiva"] = ["Deletes the current column", "Supprime la colonne active", "Elimina la columna actual"],
        ["Ctrl+Z nel testo per annullare"] = ["Ctrl+Z in the text to undo", "Ctrl+Z dans le texte pour annuler", "Ctrl+Z en el texto para deshacer"],

        // ---- pictures
        ["Immagini"] = ["Pictures", "Images", "Imágenes"],
        ["Doppio clic per aprirla, clic destro per la dimensione"] = ["Double-click to open it, right-click to change its size", "Double-clic pour l'ouvrir, clic droit pour la taille", "Doble clic para abrirla, clic derecho para el tamaño"],
        ["Immagine non trovata: {0}"] = ["Picture not found: {0}", "Image introuvable : {0}", "No se encuentra la imagen: {0}"],
        ["Piccola"] = ["Small", "Petite", "Pequeña"],
        ["Media"] = ["Medium", "Moyenne", "Mediana"],
        ["Grande"] = ["Large", "Grande", "Grande"],
        ["Dimensione originale"] = ["Original size", "Taille d'origine", "Tamaño original"],
        ["Togli dalla nota"] = ["Remove from the note", "Retirer de la note", "Quitar de la nota"],
        ["Non riesco a salvare l'immagine: {0}"] = ["Cannot save the picture: {0}", "Impossible d'enregistrer l'image : {0}", "No se puede guardar la imagen: {0}"],

        // ---- help
        ["Aiuto"] = ["Help", "Aide", "Ayuda"],
        ["Cosa puoi fare"] = ["What you can do", "Ce que vous pouvez faire", "Qué puedes hacer"],
        ["Le note"] = ["Notes", "Les notes", "Las notas"],
        ["crea una nota nuova"] = ["creates a new note", "crée une nouvelle note", "crea una nota nueva"],
        ["nota rapida, da qualsiasi programma"] = ["quick note, from any program", "note rapide, depuis n'importe quel programme", "nota rápida, desde cualquier programa"],
        ["cerca nelle note di tutti i file"] = ["searches the notes of all the files", "cherche dans les notes de tous les fichiers", "busca en las notas de todos los archivos"],
        ["Clic destro"] = ["Right-click", "Clic droit", "Clic derecho"],
        ["su note e cartelle: preferiti, lucchetto, PDF, stampa, rinomina, sposta, archivia, elimina"] = ["on notes and folders: favorites, padlock, PDF, print, rename, move, archive, delete", "sur les notes et dossiers : favoris, cadenas, PDF, imprimer, renommer, déplacer, archiver, supprimer", "en notas y carpetas: favoritos, candado, PDF, imprimir, cambiar nombre, mover, archivar, eliminar"],
        ["Trascina"] = ["Drag", "Glisser", "Arrastrar"],
        ["note e cartelle per riordinarle"] = ["notes and folders to rearrange them", "les notes et les dossiers pour les réorganiser", "las notas y carpetas para ordenarlas"],
        ["Scrivere"] = ["Writing", "Écrire", "Escribir"],
        ["su una riga vuota: titoli, elenchi, tabelle, immagini"] = ["on an empty line: headings, lists, tables, pictures", "sur une ligne vide : titres, listes, tableaux, images", "en una línea vacía: títulos, listas, tablas, imágenes"],
        ["grassetto, corsivo, evidenziato"] = ["bold, italic, highlight", "gras, italique, surligné", "negrita, cursiva, resaltado"],
        ["codice"] = ["code", "code", "código"],
        ["collega un'altra nota, come il pulsante in alto; un clic la apre"] = ["links another note, like the button above; a click opens it", "lie une autre note, comme le bouton en haut ; un clic l'ouvre", "enlaza otra nota, como el botón de arriba; un clic la abre"],
        ["#parola"] = ["#word", "#mot", "#palabra"],
        ["etichetta: la trovi a sinistra, un clic filtra le note; puoi sceglierne più di una"] = ["tag: it appears on the left, one click filters the notes; you can choose more than one", "étiquette : elle apparaît à gauche, un clic filtre les notes ; vous pouvez en choisir plusieurs", "etiqueta: aparece a la izquierda, un clic filtra las notas; puedes elegir varias"],
        ["incolla: elenchi, tabelle e grassetto di altri programmi restano tali; con Shift, solo il testo"] = ["pastes: lists, tables and bold from other programs stay as they are; with Shift, just the text", "colle : les listes, tableaux et le gras des autres programmes sont conservés ; avec Maj, le texte seul", "pega: las listas, tablas y negritas de otros programas se conservan; con Mayús, solo el texto"],
        ["Pulsante +"] = ["+ button", "Bouton +", "Botón +"],
        ["in basso a sinistra: nuovo file, o apri; sotto, esporta tutto in PDF o HTML"] = ["at the bottom left: new file, or open; below it, export everything to PDF or HTML", "en bas à gauche : nouveau fichier, ou ouvrir ; dessous, tout exporter en PDF ou HTML", "abajo a la izquierda: archivo nuevo, o abrir; debajo, exportar todo a PDF o HTML"],
        ["Nuovo file o apri"] = ["New file or open", "Nouveau fichier ou ouvrir", "Archivo nuevo o abrir"],
        ["Esporta in PDF o HTML"] = ["Export to PDF or HTML", "Exporter en PDF ou HTML", "Exportar a PDF o HTML"],
        ["Linguette"] = ["Tabs", "Onglets", "Pestañas"],
        ["a sinistra, una per file: un clic lo apre, clic destro per rinominarlo o copiarlo; trascinaci una nota per spostarla lì"] = ["on the left, one per file: click to open it, right-click to rename or copy it; drag a note onto one to move it there", "à gauche, un par fichier : un clic l'ouvre, clic droit pour le renommer ou le copier ; glissez-y une note pour la déplacer", "a la izquierda, una por archivo: un clic lo abre, clic derecho para cambiarle el nombre o copiarlo; arrastra una nota encima para moverla allí"],
        ["annulla l'ultima modifica"] = ["undoes the last change", "annule la dernière modification", "deshace el último cambio"],
        ["Da sapere"] = ["Good to know", "Bon à savoir", "Conviene saber"],
        ["Le note si salvano da sole, in un file di testo che si apre anche con il Blocco note."] = ["Notes save themselves, in a text file that Notepad can open too.", "Les notes s'enregistrent toutes seules, dans un fichier texte que le Bloc-notes peut aussi ouvrir.", "Las notas se guardan solas, en un archivo de texto que también se abre con el Bloc de notas."],
        ["La nota rapida funziona finché l'app è aperta. Per averla sempre pronta, scegli nelle impostazioni di lasciare l'app vicino all'orologio."] = ["The quick note works while the app is open. To have it always ready, choose in the settings to keep the app next to the clock.", "La note rapide fonctionne tant que l'application est ouverte. Pour l'avoir toujours prête, choisissez dans les paramètres de garder l'application près de l'horloge.", "La nota rápida funciona mientras la aplicación está abierta. Para tenerla siempre lista, elige en la configuración dejar la aplicación junto al reloj."],
        ["La X nasconde l'app vicino all'orologio. Per chiuderla: clic destro sull'icona, Esci."] = ["The X hides the app next to the clock. To close it: right-click the icon, Exit.", "Le X masque l'application près de l'horloge. Pour la fermer : clic droit sur l'icône, Quitter.", "La X oculta la aplicación junto al reloj. Para cerrarla: clic derecho en el icono, Salir."],
    };

    // Names of the folders of the file that hold archived and deleted notes: known in every language, or a PC in another one would show them as normal.
    public static readonly string[] ArchiveNames = ["Archivio", .. Texts["Archivio"]];
    public static readonly string[] TrashNames = ["Cestino", .. Texts["Cestino"]];
    /// <summary>The one of the four that is in the language of the interface.</summary>
    public static string Own(string[] names) => names[_language];

    /// <summary>The first note of a new user.</summary>
    public static string Welcome => _language switch
    {
        1 => Page("Notes", "Welcome", "Everything you see is in **a single** Markdown **file**: **#** is a folder, **##** is a note.",
            "Open PlainLeaf", "Type **/** on an empty line for the menu", "Try the quick note", "Keys", "What they do", "new note", "search", "bold / italic",
            "Write a tag such as #example to find the note from the bar on the left."),
        2 => Page("Notes", "Bienvenue", "Tout ce que vous voyez est dans **un seul fichier** Markdown : **#** est un dossier, **##** est une note.",
            "Ouvrir PlainLeaf", "Taper **/** sur une ligne vide pour le menu", "Essayer la note rapide", "Touches", "Effet", "nouvelle note", "rechercher", "gras / italique",
            "Écrivez une étiquette comme #exemple pour retrouver la note depuis la barre de gauche."),
        3 => Page("Notas", "Bienvenida", "Todo lo que ves está en **un solo archivo** Markdown: **#** es una carpeta, **##** es una nota.",
            "Abrir PlainLeaf", "Escribir **/** en una línea vacía para ver el menú", "Probar la nota rápida", "Teclas", "Qué hacen", "nota nueva", "buscar", "negrita / cursiva",
            "Escribe una etiqueta como #ejemplo para encontrar la nota desde la barra de la izquierda."),
        _ => Page("Appunti", "Benvenuto", "Tutto quello che vedi sta in **un solo file** Markdown: **#** è una cartella, **##** è una nota.",
            "Aprire PlainLeaf", "Scrivere **/** su una riga vuota per il menu", "Provare la nota rapida", "Tasto", "Cosa fa", "nuova nota", "cerca", "grassetto / corsivo",
            "Scrivi un'etichetta come #esempio per ritrovare la nota dalla barra a sinistra."),
    };

    static string Page(string folder, string title, string intro, string open, string slash, string quick, string keys, string effect, string note, string search, string bold, string tag) => $"""
        # {folder}

        ## {title}

        {intro}

        - [x] {open}
        - [ ] {slash}
        - [ ] {quick}

        | {keys} | {effect} |
        | --- | --- |
        | Ctrl+N | {note} |
        | Ctrl+F | {search} |
        | Ctrl+B / Ctrl+I | {bold} |

        {tag}

        """;
}
