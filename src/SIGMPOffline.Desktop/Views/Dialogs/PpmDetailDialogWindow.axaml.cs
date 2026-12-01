using System;
using Avalonia.Controls;
using SIGMPOffline.Desktop.Views;

namespace SIGMPOffline.Desktop.Views.Dialogs;

public partial class PpmDetailDialogWindow : Window
{
    public PpmDetailDialogWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // 920 × 880 unités logiques peuvent dépasser un écran à 150 % :
        // la fenêtre garde sa hauteur automatique mais reste dans l'écran.
        FenetreUtils.LimiterAuEcran(this);
    }
}
