// filepath: src/AFG.Shared/ViewModels/ToolboxViewModel.cs
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AFG.Shared.Models;
using AFG.Shared.Services;

namespace AFG.Shared.ViewModels;

/// <summary>
/// 表示工具箱中單一可摺疊分類群組的 ViewModel。
/// </summary>
public sealed partial class ToolboxCategoryGroupViewModel : ObservableObject
{
    public string Name { get; }
    public ObservableCollection<ToolboxItem> Items { get; } = [];

    [ObservableProperty]
    private bool _isExpanded;

    public int Count => Items.Count;
    public string HeaderText => $"{Name} ({Items.Count})";

    public event Action<string, bool>? ExpandedChanged;

    public ToolboxCategoryGroupViewModel(string name, IEnumerable<ToolboxItem> items, bool isExpanded)
    {
        Name = name;
        foreach (var item in items)
        {
            Items.Add(item);
        }
        _isExpanded = isExpanded;
    }

    partial void OnIsExpandedChanged(bool value)
    {
        ExpandedChanged?.Invoke(Name, value);
    }
}

/// <summary>
/// 管理控制項工具箱分類群組、多欄位中英文搜尋篩選、展開狀態記憶與拖曳/雙擊互動的 ViewModel。
/// </summary>
public sealed partial class ToolboxViewModel : ObservableObject
{
    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private ToolboxItem? _selectedItem;

    private readonly List<ToolboxItem> _allItems;
    private readonly Dictionary<string, bool> _savedExpandedStates = new(StringComparer.Ordinal);
    private bool _isUpdatingGroups;

    public ObservableCollection<ToolboxItem> FilteredItems { get; } = [];
    public ObservableCollection<ToolboxCategoryGroupViewModel> GroupedCategories { get; } = [];

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);
    public bool IsEmptyResult => FilteredItems.Count == 0;

    public event Action<ToolboxItem>? ItemDoubleClicked;
    public event Action<ToolboxItem>? ItemDragStarted;
    public event Action? ItemDragEnded;

    public ToolboxViewModel()
    {
        _allItems = ToolboxService.GetAvailableItems().ToList();
        foreach (var category in ToolboxService.CategoryOrder)
        {
            _savedExpandedStates[category] = ToolboxService.DefaultExpandedCategories.Contains(category);
        }
        RefreshFilteredItems();
    }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilteredItems();
    }

    [RelayCommand]
    public void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    public void ExpandAll()
    {
        SetAllGroupsExpanded(true);
    }

    [RelayCommand]
    public void CollapseAll()
    {
        SetAllGroupsExpanded(false);
    }

    public void TriggerDoubleClick(ToolboxItem item) => ItemDoubleClicked?.Invoke(item);
    public void StartDrag(ToolboxItem item) => ItemDragStarted?.Invoke(item);
    public void EndDrag() => ItemDragEnded?.Invoke();

    private void SetAllGroupsExpanded(bool expanded)
    {
        _isUpdatingGroups = true;
        try
        {
            foreach (var category in _savedExpandedStates.Keys.ToList())
            {
                _savedExpandedStates[category] = expanded;
            }
            foreach (var group in GroupedCategories)
            {
                _savedExpandedStates[group.Name] = expanded;
                group.IsExpanded = expanded;
            }
        }
        finally
        {
            _isUpdatingGroups = false;
        }
    }

    private void OnGroupExpandedChanged(string categoryName, bool isExpanded)
    {
        if (!_isUpdatingGroups && !HasSearchText)
        {
            _savedExpandedStates[categoryName] = isExpanded;
        }
    }

    private void RefreshFilteredItems()
    {
        var query = SearchText.Trim();
        var terms = string.IsNullOrEmpty(query)
            ? []
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var matches = terms.Length == 0
            ? _allItems
            : _allItems.Where(item => MatchesAllTerms(item, terms)).ToList();

        FilteredItems.Clear();
        foreach (var item in matches)
        {
            FilteredItems.Add(item);
        }

        _isUpdatingGroups = true;
        try
        {
            foreach (var oldGroup in GroupedCategories)
            {
                oldGroup.ExpandedChanged -= OnGroupExpandedChanged;
            }
            GroupedCategories.Clear();

            var orderedCategories = ToolboxService.CategoryOrder
                .Concat(_allItems.Select(i => i.Category).Where(c => !ToolboxService.CategoryOrder.Contains(c, StringComparer.Ordinal)))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var isSearching = terms.Length > 0;
            foreach (var category in orderedCategories)
            {
                var groupItems = matches.Where(i => string.Equals(i.Category, category, StringComparison.Ordinal)).ToList();
                if (isSearching && groupItems.Count == 0)
                {
                    continue;
                }

                var isExpanded = isSearching
                    ? true
                    : _savedExpandedStates.GetValueOrDefault(category, false);

                var groupVm = new ToolboxCategoryGroupViewModel(category, groupItems, isExpanded);
                groupVm.ExpandedChanged += OnGroupExpandedChanged;
                GroupedCategories.Add(groupVm);
            }
        }
        finally
        {
            _isUpdatingGroups = false;
        }

        OnPropertyChanged(nameof(HasSearchText));
        OnPropertyChanged(nameof(IsEmptyResult));
    }

    private static bool MatchesAllTerms(ToolboxItem item, string[] terms)
    {
        foreach (var term in terms)
        {
            var matched =
                item.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.IconGlyph.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(item.DefaultContent) && item.DefaultContent.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(item.SearchKeywords) && item.SearchKeywords.Contains(term, StringComparison.OrdinalIgnoreCase));

            if (!matched)
            {
                return false;
            }
        }
        return true;
    }
}
