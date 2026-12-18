using System.Windows.Controls;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;

namespace Poe2Pricer.Ui.Fork;

// The Fork tab of the program window: the view of ForkTabModel. The model reads the fork's
// settings and the program's own (for the keys the program has taken) when the tab is made.
public partial class ForkTab : UserControl
{
    public ForkTab()
    {
        InitializeComponent();
        // The program's settings as saved: what the hook holds besides the fork's keys.
        DataContext = new ForkTabModel(ForkSettings.Load(out var problem), Settings.Load(), problem);
    }

    // For the window's "Save": the model whose settings it writes along (MainWindow wires it).
    public ForkTabModel Model => (ForkTabModel)DataContext;
}
