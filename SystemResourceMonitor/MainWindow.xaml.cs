using System;
using System.Windows;
using SystemResourceMonitor.ViewModels;

namespace SystemResourceMonitor
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.Dispose();
            }
            base.OnClosed(e);
        }
    }
}