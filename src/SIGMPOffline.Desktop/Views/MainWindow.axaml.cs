using Avalonia.Controls;

namespace SIGMPOffline.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // À 125 %, 150 % ou 200 %, une fenêtre de 1200 × 720 unités
        // logiques peut dépasser l'écran : on la ramène dans la zone utile.
        FenetreUtils.AjusterAuEcran(this);
    }
}