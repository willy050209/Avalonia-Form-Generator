using System.Collections.Immutable;
using System.Text.Json;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Serialization;
using AFG.Core.Validation;
using FluentAssertions;

namespace AFG.Core.Tests;

public class MultiFormCoreTests
{
    [Fact]
    public void NavigationMode_And_NavigationActionDefinition_ShouldExposeExpectedDefaults()
    {
        Enum.GetNames<NavigationMode>().Should().Equal("None", "Navigate", "GoBack", "ShowWindow", "ShowDialog");

        var def = new NavigationActionDefinition();
        def.Mode.Should().Be(NavigationMode.None);
        def.TargetFormName.Should().BeNull();
        def.ParameterExpression.Should().BeNull();

        var nav = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "SelectedId");
        nav.Mode.Should().Be(NavigationMode.Navigate);
        nav.TargetFormName.Should().Be("DetailView");
        nav.ParameterExpression.Should().Be("SelectedId");
    }

    [Fact]
    public void EventMappingDefinition_ShouldPreserveCompatibilityAndIncludeNavigationInEqualityAndHashCode()
    {
        var empty = new EventMappingDefinition();
        empty.Navigation.Should().BeNull();

        var legacy = new EventMappingDefinition("Click", "SubmitCommand", null, true, null, false, []);
        legacy.Navigation.Should().BeNull();

        var nav1 = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "ItemId");
        var nav2 = new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "ItemId");
        var navDiffTarget = new NavigationActionDefinition(NavigationMode.Navigate, "SettingsView", "ItemId");
        var navGoBack = new NavigationActionDefinition(NavigationMode.GoBack);

        var e1 = new EventMappingDefinition("Click", "OpenCommand", Navigation: nav1);
        var e2 = new EventMappingDefinition("Click", "OpenCommand", Navigation: nav2);
        var e3 = new EventMappingDefinition("Click", "OpenCommand", Navigation: navDiffTarget);
        var e4 = new EventMappingDefinition("Click", "OpenCommand", Navigation: navGoBack);
        var eNull = new EventMappingDefinition("Click", "OpenCommand");

        e1.Should().Be(e2);
        e1.GetHashCode().Should().Be(e2.GetHashCode());
        e1.Should().NotBe(e3);
        e1.Should().NotBe(e4);
        e1.Should().NotBe(eNull);
        eNull.Should().NotBe(e1);
    }

    [Fact]
    public void AfgSerializer_SerializeAndDeserializeProject_ShouldRoundTripMultiFormAndUpgradeLegacySingleForm()
    {
        Action nullSerialize = () => AfgSerializer.SerializeProject(null!);
        nullSerialize.Should().Throw<ArgumentNullException>();

        Action nullDeserialize = () => AfgSerializer.DeserializeProject(null!);
        nullDeserialize.Should().Throw<ArgumentNullException>();

        Action literalNull = () => AfgSerializer.DeserializeProject("null");
        literalNull.Should().Throw<JsonException>();

        Action nonObject = () => AfgSerializer.DeserializeProject("[]");
        nonObject.Should().Throw<JsonException>();

        Action invalidJson = () => AfgSerializer.DeserializeProject("{ invalid");
        invalidJson.Should().Throw<JsonException>();

        // 1. Multi-form round-trip
        var detailDoc = FormDocument.CreateDefault("DetailView") with
        {
            ViewModelClassName = "DetailViewModel",
            RootNode = new AstNode
            {
                Id = "detail_root",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "btn_back",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "BackCommand", IsAsync: false, Navigation: new NavigationActionDefinition(NavigationMode.GoBack))]
                    }
                ]
            }
        };

        var mainDoc = FormDocument.CreateDefault("MainFormView") with
        {
            ViewModelClassName = "MainFormViewModel",
            RootNode = new AstNode
            {
                Id = "main_root",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "btn_open",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "OpenDetailCommand", Navigation: new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "CurrentId"))]
                    }
                ]
            }
        };

        var project = new FormProjectDefinition
        {
            ProjectName = "OrdersApp",
            RootNamespace = "OrdersApp",
            Title = "Orders",
            InitialFormName = "MainFormView",
            TargetLanguage = TargetLanguage.CSharp,
            Documents = [mainDoc, detailDoc]
        };

        var projectJson = AfgSerializer.SerializeProject(project);
        projectJson.Should().Contain("\"documents\"");
        projectJson.Should().Contain("\"navigation\"");

        var roundTripped = AfgSerializer.DeserializeProject(projectJson);
        roundTripped.ProjectName.Should().Be("OrdersApp");
        roundTripped.InitialFormName.Should().Be("MainFormView");
        roundTripped.Documents.Should().HaveCount(2);
        roundTripped.Documents[0].RootNode.Children[0].Events[0].Navigation
            .Should().Be(new NavigationActionDefinition(NavigationMode.Navigate, "DetailView", "CurrentId"));
        roundTripped.Documents[1].RootNode.Children[0].Events[0].Navigation
            .Should().Be(new NavigationActionDefinition(NavigationMode.GoBack));

        // 2. Legacy single-form JSON auto-upgrade
        var singleJson = AfgSerializer.SerializeDocument(mainDoc);
        var upgraded = AfgSerializer.DeserializeProject(singleJson);
        upgraded.Documents.Should().HaveCount(1);
        upgraded.InitialFormName.Should().Be("MainFormView");
        upgraded.Documents[0].ViewClassName.Should().Be("MainFormView");
    }

    [Fact]
    public void AstValidator_ValidateProject_ShouldEnforceAllMultiFormRules()
    {
        Action nullArg = () => AstValidator.ValidateProject(null!);
        nullArg.Should().Throw<ArgumentNullException>();

        // AFG401: Empty Documents
        var emptyProj = new FormProjectDefinition { Documents = [] };
        AstValidator.ValidateProject(emptyProj).Errors.Should().Contain(e => e.ErrorCode == "AFG401");

        // Valid multi-form project with Navigate, GoBack, ShowWindow, ShowDialog, None
        var mainDoc = FormDocument.CreateDefault("MainFormView") with
        {
            ViewModelClassName = "MainFormViewModel",
            Events = [new EventMappingDefinition("Loaded", "InitCommand", Navigation: new NavigationActionDefinition(NavigationMode.None))],
            RootNode = new AstNode
            {
                Id = "root1",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "b1",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "NavCommand", Navigation: new NavigationActionDefinition(NavigationMode.Navigate, "SecondView"))]
                    },
                    new AstNode
                    {
                        Id = "b2",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "WinCommand", Navigation: new NavigationActionDefinition(NavigationMode.ShowWindow, "SecondView"))]
                    },
                    new AstNode
                    {
                        Id = "b3",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "DlgCommand", Navigation: new NavigationActionDefinition(NavigationMode.ShowDialog, "SecondView"))]
                    },
                    new AstNode
                    {
                        Id = "b4",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "BackCommand", Navigation: new NavigationActionDefinition(NavigationMode.GoBack))]
                    }
                ]
            }
        };

        var secondDoc = FormDocument.CreateDefault("SecondView") with
        {
            ViewModelClassName = "SecondViewModel",
            RootNode = new AstNode { Id = "root2", Type = ControlType.Canvas }
        };

        var validProj = new FormProjectDefinition
        {
            InitialFormName = "MainFormView",
            Documents = [mainDoc, secondDoc]
        };
        AstValidator.ValidateProject(validProj).Errors.Should().BeEmpty();

        // AFG402 (dup ViewClassName), AFG403 (dup ViewModelClassName), AFG404 (missing InitialFormName)
        var dupProj = new FormProjectDefinition
        {
            InitialFormName = "DoesNotExistView",
            Documents =
            [
                mainDoc,
                secondDoc with { ViewClassName = "MainFormView", ViewModelClassName = "MainFormViewModel" }
            ]
        };
        var dupErrors = AstValidator.ValidateProject(dupProj).Errors;
        dupErrors.Should().Contain(e => e.ErrorCode == "AFG402");
        dupErrors.Should().Contain(e => e.ErrorCode == "AFG403");
        dupErrors.Should().Contain(e => e.ErrorCode == "AFG404");

        // AFG405: Missing/empty TargetFormName on both control & form events, plus nested ValidateDocument error
        var badTargetDoc = mainDoc with
        {
            ViewClassName = "", // triggers nested AFG001
            Events = [new EventMappingDefinition("Loaded", "OpenMissingCommand", Navigation: new NavigationActionDefinition(NavigationMode.ShowDialog, "MissingView"))],
            RootNode = new AstNode
            {
                Id = "root_bad",
                Type = ControlType.Canvas,
                Children =
                [
                    new AstNode
                    {
                        Id = "b_empty",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "EmptyTargetCommand", Navigation: new NavigationActionDefinition(NavigationMode.Navigate, ""))]
                    },
                    new AstNode
                    {
                        Id = "b_missing",
                        Type = ControlType.Button,
                        Events = [new EventMappingDefinition("Click", "MissingTargetCommand", Navigation: new NavigationActionDefinition(NavigationMode.ShowWindow, "NoSuchView"))]
                    }
                ]
            }
        };
        var badProj = new FormProjectDefinition
        {
            InitialFormName = "SecondView",
            Documents = [badTargetDoc, secondDoc]
        };
        var badErrors = AstValidator.ValidateProject(badProj).Errors;
        badErrors.Should().Contain(e => e.ErrorCode == "AFG001");
        badErrors.Count(e => e.ErrorCode == "AFG405").Should().Be(3);

        // Blank InitialFormName also triggers AFG404
        var blankInitial = validProj with { InitialFormName = "  " };
        AstValidator.ValidateProject(blankInitial).Errors.Should().Contain(e => e.ErrorCode == "AFG404");
    }
}
