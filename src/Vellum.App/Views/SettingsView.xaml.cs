using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vellum.App.ViewModels;

namespace Vellum.App.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        private void InstallPathBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (DataContext is SettingsViewModel vm)
                vm.CommitDefaultInstallPath();
        }

        private void InstallPathBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is SettingsViewModel vm)
                vm.CommitDefaultInstallPath();
        }

        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = string.IsNullOrEmpty(e.Text) || !e.Text.All(char.IsDigit);
        }

        private void NumericOnly_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                var text = e.DataObject.GetData(typeof(string)) as string;
                if (string.IsNullOrEmpty(text) || !text.All(char.IsDigit))
                    e.CancelCommand();
            }
            else
            {
                e.CancelCommand();
            }
        }
    }
}
