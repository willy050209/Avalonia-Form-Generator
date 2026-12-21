// filepath: tests/AFG.Core.Tests/ToolboxViewModelTests.cs
using System;
using System.Linq;
using AFG.Core.Enums;
using AFG.Shared.Models;
using AFG.Shared.Services;
using AFG.Shared.ViewModels;
using FluentAssertions;
using Xunit;

namespace AFG.Core.Tests;

public sealed class ToolboxViewModelTests
{
    [Fact]
    public void ToolboxService_ShouldContainAllControlTypesAcrossSixOrderedCategories()
    {
        var items = ToolboxService.GetAvailableItems();
        items.Should().HaveCount(31);

        var allControlTypes = Enum.GetValues<ControlType>();
        items.Select(i => i.Type).Should().BeEquivalentTo(allControlTypes);

        ToolboxService.CategoryOrder.Should().Equal(
            "常用控制項",
            "資料與選擇",
            "圖片與多媒體",
            "佈局容器",
            "對話方塊",
            "系統與服務");
    }

    [Fact]
    public void ToolboxViewModel_InitialState_ShouldLoadGroupedCategoriesWithDefaultExpansion()
    {
        var vm = new ToolboxViewModel();
        vm.FilteredItems.Should().HaveCount(31);
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "Button");
        vm.SelectedItem.Should().BeNull();
        vm.HasSearchText.Should().BeFalse();
        vm.IsEmptyResult.Should().BeFalse();

        vm.GroupedCategories.Select(g => g.Name).Should().Equal(ToolboxService.CategoryOrder);
        vm.GroupedCategories.Single(g => g.Name == "常用控制項").IsExpanded.Should().BeTrue();
        vm.GroupedCategories.Single(g => g.Name == "佈局容器").IsExpanded.Should().BeTrue();
        vm.GroupedCategories.Single(g => g.Name == "資料與選擇").IsExpanded.Should().BeFalse();
        vm.GroupedCategories.Single(g => g.Name == "圖片與多媒體").IsExpanded.Should().BeFalse();
        vm.GroupedCategories.Single(g => g.Name == "對話方塊").IsExpanded.Should().BeFalse();
        vm.GroupedCategories.Single(g => g.Name == "系統與服務").IsExpanded.Should().BeFalse();

        vm.GroupedCategories.Single(g => g.Name == "常用控制項").Count.Should().Be(7);
        vm.GroupedCategories.Single(g => g.Name == "常用控制項").HeaderText.Should().Be("常用控制項 (7)");
    }

    [Fact]
    public void FilteredItems_WhenSearchTextSet_ShouldFilterByDisplayName()
    {
        var vm = new ToolboxViewModel();
        vm.SearchText = "Box";

        vm.FilteredItems.Should().NotBeEmpty();
        vm.FilteredItems.Should().OnlyContain(i => i.DisplayName.Contains("Box", StringComparison.OrdinalIgnoreCase));
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "TextBox");
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "CheckBox");
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "PictureBox");
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "ComboBox");
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "ListBox");
        vm.FilteredItems.Should().Contain(i => i.DisplayName == "MessageBox");
    }

    [Theory]
    [InlineData("按鈕", "Button")]
    [InlineData("表格", "DataGrid")]
    [InlineData("藍牙", "BluetoothClient")]
    [InlineData("計時", "DispatcherTimer")]
    [InlineData("彈窗", "MessageBox")]
    [InlineData("容器", "Grid")]
    [InlineData("Wrp", "WrapPanel")]
    [InlineData("對話方塊 儲存", "SaveFileDialog")]
    [InlineData("Debug Console", "DebugConsole")]
    public void Search_ShouldMatchChineseKeywordsCategoryGlyphAndMultiTerms(string query, string expectedDisplayName)
    {
        var vm = new ToolboxViewModel { SearchText = query };

        vm.HasSearchText.Should().BeTrue();
        vm.IsEmptyResult.Should().BeFalse();
        vm.FilteredItems.Should().Contain(i => i.DisplayName == expectedDisplayName);
        vm.GroupedCategories.Should().NotBeEmpty();
        vm.GroupedCategories.Should().OnlyContain(g => g.IsExpanded && g.Count > 0);
    }

    [Fact]
    public void Search_WhenNoMatch_ShouldSetIsEmptyResultAndClearRestoresSavedExpansion()
    {
        var vm = new ToolboxViewModel();

        // 使用者手動調整展開狀態：收合常用控制項、展開系統與服務
        vm.GroupedCategories.Single(g => g.Name == "常用控制項").IsExpanded = false;
        vm.GroupedCategories.Single(g => g.Name == "系統與服務").IsExpanded = true;

        // 搜尋時自動展開符合分類、隱藏空分類
        vm.SearchText = "藍牙";
        vm.GroupedCategories.Should().HaveCount(1);
        vm.GroupedCategories[0].Name.Should().Be("系統與服務");
        vm.GroupedCategories[0].IsExpanded.Should().BeTrue();

        // 查無結果
        vm.SearchText = "zzz_no_such_control_999";
        vm.IsEmptyResult.Should().BeTrue();
        vm.FilteredItems.Should().BeEmpty();
        vm.GroupedCategories.Should().BeEmpty();

        // 清除搜尋後還原使用者原先狀態
        vm.ClearSearchCommand.Execute(null);
        vm.HasSearchText.Should().BeFalse();
        vm.IsEmptyResult.Should().BeFalse();
        vm.GroupedCategories.Should().HaveCount(6);
        vm.GroupedCategories.Single(g => g.Name == "常用控制項").IsExpanded.Should().BeFalse();
        vm.GroupedCategories.Single(g => g.Name == "佈局容器").IsExpanded.Should().BeTrue();
        vm.GroupedCategories.Single(g => g.Name == "系統與服務").IsExpanded.Should().BeTrue();
    }

    [Fact]
    public void ExpandAll_And_CollapseAll_ShouldUpdateAllGroupsAndPersist()
    {
        var vm = new ToolboxViewModel();

        vm.ExpandAllCommand.Execute(null);
        vm.GroupedCategories.Should().OnlyContain(g => g.IsExpanded);

        vm.CollapseAllCommand.Execute(null);
        vm.GroupedCategories.Should().OnlyContain(g => !g.IsExpanded);

        // 搜尋再清除後維持全部收合
        vm.SearchText = "Button";
        vm.GroupedCategories.Should().HaveCount(1);
        vm.GroupedCategories[0].IsExpanded.Should().BeTrue();

        vm.ClearSearchCommand.Execute(null);
        vm.GroupedCategories.Should().OnlyContain(g => !g.IsExpanded);
    }

    [Fact]
    public void SelectedItem_WhenUpdated_ShouldNotifyChange()
    {
        var vm = new ToolboxViewModel();
        var item = vm.FilteredItems.First(i => i.DisplayName == "Button");

        var changed = false;
        vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(vm.SelectedItem))
            {
                changed = true;
            }
        };

        vm.SelectedItem = item;

        changed.Should().BeTrue();
        vm.SelectedItem.Should().Be(item);
    }

    [Fact]
    public void DragAndDoubleClickEvents_ShouldFireProperCallbacks()
    {
        var vm = new ToolboxViewModel();
        var item = vm.FilteredItems.First();

        ToolboxItem? draggedItem = null;
        var dragEnded = false;
        ToolboxItem? doubleClickedItem = null;

        vm.ItemDragStarted += i => draggedItem = i;
        vm.ItemDragEnded += () => dragEnded = true;
        vm.ItemDoubleClicked += i => doubleClickedItem = i;

        vm.StartDrag(item);
        draggedItem.Should().Be(item);

        vm.EndDrag();
        dragEnded.Should().BeTrue();

        vm.TriggerDoubleClick(item);
        doubleClickedItem.Should().Be(item);
    }
}
