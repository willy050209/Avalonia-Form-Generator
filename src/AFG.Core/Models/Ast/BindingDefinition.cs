// filepath: src/AFG.Core/Models/Ast/BindingDefinition.cs
namespace AFG.Core.Models.Ast;

/// <summary>
/// 表示 View 控制項屬性與 ViewModel 屬性之間的綁定定義。
/// </summary>
/// <param name="TargetProperty">View 端控制項屬性名稱（例如 Text, IsEnabled, SelectedItem）。</param>
/// <param name="ViewModelProperty">ViewModel 端的屬性名稱（例如 Username, IsBusy）。</param>
/// <param name="Mode">綁定模式（預設、單向、雙向等）。</param>
/// <param name="CustomDataType">自訂 C# 資料型別（例如 int, decimal, ObservableCollection&lt;T&gt; 等，若為 null 則自動推斷）。</param>
/// <param name="Converter">轉換器型別名稱或標籤（可為 null）。</param>
/// <param name="StringFormat">字串格式化規則（例如 "{0:C}"）。</param>
/// <param name="FallbackValue">綁定失敗時的預設值。</param>
public sealed record BindingDefinition(
    string TargetProperty,
    string ViewModelProperty,
    BindingMode Mode = BindingMode.Default,
    string? CustomDataType = null,
    string? Converter = null,
    string? StringFormat = null,
    string? FallbackValue = null)
{
    public BindingDefinition() : this(string.Empty, string.Empty) { }
}

/// <summary>
/// 表示注入至 ViewModel 的服務相依性定義。
/// </summary>
/// <param name="InterfaceName">服務介面名稱（例如 IOrderService, IUserService）。</param>
/// <param name="ImplementationName">服務實作類別名稱（例如 OrderService, UserService）。</param>
/// <param name="Lifetime">生命週期（Singleton / Transient / Scoped）。</param>
public sealed record ServiceDependencyDefinition(
    string InterfaceName,
    string? ImplementationName = null,
    string Lifetime = "Singleton")
{
    public ServiceDependencyDefinition() : this(string.Empty) { }
}

/// <summary>
/// 表示事件或命令之單一參數定義（支援名稱、C# 型別、常數值或 ViewModel 綁定路徑）。
/// </summary>
/// <param name="Name">參數變數名稱（例如 sender, e, id, keyword）。</param>
/// <param name="Type">C# 型別（例如 object?, RoutedEventArgs, int, string）。</param>
/// <param name="ValueOrPath">綁定路徑或常數值（若為 null 則代表由事件原生提供或無需額外傳入）。</param>
/// <param name="IsConstant">是否為靜態常數值。</param>
public sealed record EventParameterDefinition(
    string Name,
    string Type = "object?",
    string? ValueOrPath = null,
    bool IsConstant = false)
{
    public EventParameterDefinition() : this("parameter", "object?", null, false) { }
}

/// <summary>
/// 表示事件觸發時執行的表單導覽動作定義。
/// </summary>
/// <param name="Mode">導覽切換模式（預設為 None）。</param>
/// <param name="TargetFormName">目標表單 View 類別名稱（GoBack 與 None 可為 null）。</param>
/// <param name="ParameterExpression">選填的導覽參數運算式（屬性路徑或常數值）。</param>
public sealed record NavigationActionDefinition(
    NavigationMode Mode = NavigationMode.None,
    string? TargetFormName = null,
    string? ParameterExpression = null);

/// <summary>
/// 表示 View 控制項事件至 ViewModel RelayCommand 的映射定義（支援多參數傳遞、同步/非同步、CommandParameter 與表單導覽）。
/// </summary>
/// <param name="EventName">事件名稱（例如 Click, SelectionChanged, Tapped）。</param>
/// <param name="CommandProperty">ViewModel 端 Command 屬性名稱（例如 SubmitCommand, DeleteItemCommand）。</param>
/// <param name="CommandParameterProperty">單一參數之傳遞屬性路徑或常數值（向後相容欄位）。</param>
/// <param name="IsAsync">是否生成非同步命令 Task 方法（預設為 true）。</param>
/// <param name="ParameterType">單一參數之 C# 型別（向後相容欄位）。</param>
/// <param name="IsConstantParameter">單一參數是否為靜態常數值（向後相容欄位）。</param>
/// <param name="Parameters">多參數配置清單（若非 null 且有元素則優先採用）。</param>
/// <param name="Navigation">選填的多表單導覽動作定義。</param>
public sealed record EventMappingDefinition(
    string EventName,
    string CommandProperty,
    string? CommandParameterProperty = null,
    bool IsAsync = true,
    string? ParameterType = null,
    bool IsConstantParameter = false,
    ImmutableList<EventParameterDefinition>? Parameters = null,
    NavigationActionDefinition? Navigation = null)
{
    public EventMappingDefinition() : this(string.Empty, string.Empty, null, true, null, false, [], null) { }

    /// <summary>
    /// 取得所有有效的參數定義清單（若 Parameters 為空且存在舊版單一參數設定，自動向後相容轉譯）。
    /// </summary>
    public ImmutableList<EventParameterDefinition> GetEffectiveParameters()
    {
        if (Parameters is { Count: > 0 })
        {
            return Parameters;
        }

        if (!string.IsNullOrWhiteSpace(ParameterType) || !string.IsNullOrWhiteSpace(CommandParameterProperty))
        {
            var paramType = !string.IsNullOrWhiteSpace(ParameterType) ? ParameterType.Trim() : "object?";
            var paramName = ControlEventCatalog.GetDefaultParameterName(paramType, !string.IsNullOrWhiteSpace(CommandParameterProperty) ? CommandParameterProperty : null);
            return [new EventParameterDefinition(paramName, paramType, CommandParameterProperty, IsConstantParameter)];
        }

        return [];
    }

    public bool Equals(EventMappingDefinition? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        if (EventName != other.EventName ||
            CommandProperty != other.CommandProperty ||
            CommandParameterProperty != other.CommandParameterProperty ||
            IsAsync != other.IsAsync ||
            ParameterType != other.ParameterType ||
            IsConstantParameter != other.IsConstantParameter ||
            !Equals(Navigation, other.Navigation))
        {
            return false;
        }

        var p1 = Parameters ?? [];
        var p2 = other.Parameters ?? [];
        return p1.SequenceEqual(p2);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EventName);
        hash.Add(CommandProperty);
        hash.Add(CommandParameterProperty);
        hash.Add(IsAsync);
        hash.Add(ParameterType);
        hash.Add(IsConstantParameter);
        hash.Add(Navigation);
        if (Parameters is not null)
        {
            foreach (var p in Parameters)
            {
                hash.Add(p);
            }
        }
        return hash.ToHashCode();
    }
}
