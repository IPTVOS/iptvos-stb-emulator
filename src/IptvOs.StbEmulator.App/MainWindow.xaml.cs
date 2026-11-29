using System.Windows;
using IptvOs.StbEmulator.Core;

namespace IptvOs.StbEmulator.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = ProductInfo.Name;
        TitleText.Text = ProductInfo.Name;
        TaglineText.Text = ProductInfo.Tagline;
        DisclaimerText.Text = ProductInfo.Disclaimer;
    }
}
