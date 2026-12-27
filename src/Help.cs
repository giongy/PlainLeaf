using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace PlainLeaf;

/// <summary>A text of the interface in XAML: {l:T 'Annulla'}.</summary>
public class T(string text) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider services) => L.T(text);
}

/// <summary>The short guide opened by the "?" on the note.</summary>
public class HelpPopup : Popup
{
    readonly StackPanel _panel = new() { Margin = new Thickness(20, 16, 20, 18) };
    int _closedAt;

    public HelpPopup(FrameworkElement button)
    {
        PlacementTarget = button;
        Placement = PlacementMode.Custom;
        CustomPopupPlacementCallback = (popup, target, _) => [new CustomPopupPlacement(new Point(target.Width - popup.Width, -popup.Height - 8), PopupPrimaryAxis.None)];
        AllowsTransparency = true;
        StaysOpen = false;
        var card = new Border { Width = 460, CornerRadius = Ui.PopupCorner, BorderThickness = new Thickness(1), Child = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } };
        card.SetResourceReference(Border.BackgroundProperty, "Popup");
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        Child = card;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == IsOpenProperty && !(bool)e.NewValue) _closedAt = Environment.TickCount; // the Closed event comes later than the click
        base.OnPropertyChanged(e);
    }

    /// <summary>A click on the button while the guide is open has already closed it: it must not open again.</summary>
    public void Toggle(double maxHeight)
    {
        if (IsOpen || Environment.TickCount - _closedAt < 250) { IsOpen = false; return; }
        ((Border)Child).MaxHeight = Math.Max(200, maxHeight);
        Fill();
        IsOpen = true;
    }

    void Fill()
    {
        _panel.Children.Clear();
        Text(L.T("Cosa puoi fare"), 18, 0);
        Text(L.T("Le note"), 14, 12);
        Row("Ctrl+N", L.T("crea una nota nuova"));
        if (App.Settings.QuickKey != "") Row(App.Settings.QuickKey, L.T("nota rapida, da qualsiasi programma"));
        Row("Ctrl+F", L.T("cerca nelle note di tutti i file"));
        Row("Ctrl+P", L.T("stampa la nota aperta"));
        Row(L.T("Clic destro"), L.T("su note e cartelle: preferiti, lucchetto, PDF, stampa, rinomina, sposta, archivia, elimina"));
        Row(L.T("Trascina"), L.T("note e cartelle per riordinarle"));
        Text(L.T("Scrivere"), 14, 14);
        Row("/", L.T("su una riga vuota: titoli, elenchi, tabelle, immagini"));
        Row("Ctrl+B, I, H", L.T("grassetto, corsivo, evidenziato"));
        Row("Ctrl+E", L.T("codice"));
        Row("[[", L.T("collega un'altra nota, come il pulsante in alto; un clic la apre"));
        Row(L.T("#parola"), L.T("etichetta: la trovi a sinistra, un clic filtra le note; puoi sceglierne più di una"));
        Row("Ctrl+V", L.T("incolla: elenchi, tabelle e grassetto di altri programmi restano tali; con Shift, solo il testo"));
        Row(L.T("Linguette"), L.T("a sinistra, una per file: un clic lo apre, clic destro per rinominarlo o copiarlo; trascinaci una nota per spostarla lì"));
        Row(L.T("Pulsante +"), L.T("in basso a sinistra: nuovo file, o apri; sotto, esporta tutto in PDF o HTML"));
        Row("Ctrl+Z", L.T("annulla l'ultima modifica"));
        Text(L.T("Da sapere"), 14, 14);
        Text(L.T("Le note si salvano da sole, in un file di testo che si apre anche con il Blocco note."), 13, 4, false);
        Text(App.Settings.StayInTray ? L.T("La X nasconde l'app vicino all'orologio. Per chiuderla: clic destro sull'icona, Esci.")
            : L.T("La nota rapida funziona finché l'app è aperta. Per averla sempre pronta, scegli nelle impostazioni di lasciare l'app vicino all'orologio."), 13, 6, false);
    }

    static TextBlock Block(string text, double size, bool bold, string colour) =>
        new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }.Ink(colour);

    void Text(string text, double size, double above, bool bold = true)
    {
        var t = Block(text, size, bold, "Fg");
        t.Margin = new Thickness(0, above, 0, 0);
        _panel.Children.Add(t);
    }

    void Row(string keys, string what)
    {
        var k = Block(keys, 13, true, "Accent");
        k.Width = 112;
        DockPanel.SetDock(k, Dock.Left);
        _panel.Children.Add(new DockPanel { Margin = new Thickness(0, 5, 0, 0), Children = { k, Block(what, 13, false, "Fg") } });
    }
}
