using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TakkoClothesEditer.Constants;

namespace TakkoClothesEditer.Views;

/// <summary>
/// A searchable reference for the concepts behind GTA clothing.
/// </summary>
/// <remarks>
/// Deliberately read-only and non-modal: it is meant to be left open beside the main window while
/// working, not answered and dismissed.
/// </remarks>
public partial class GlossaryWindow : Window
{
    public GlossaryWindow()
    {
        InitializeComponent();
        ApplyFilter(string.Empty);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(SearchBox.Text);
    }

    private void ApplyFilter(string query)
    {
        var view = new ListCollectionView(Glossary.Search(query).ToList());
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Glossary.Entry.Category)));

        EntriesList.ItemsSource = view;
    }
}
