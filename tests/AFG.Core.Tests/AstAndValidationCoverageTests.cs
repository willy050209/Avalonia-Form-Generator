using System.Collections.Immutable;
using System.Text.Json;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Logic;
using AFG.Core.Serialization;
using AFG.Core.Validation;
using FluentAssertions;

namespace AFG.Core.Tests;

public class AstAndValidationCoverageTests
{
    [Fact]
    public void AstTreeOperations_AllBranchesAndEdgeCases_ShouldBeCovered()
    {
        var btn1 = new AstNode { Id = "b1", Name = "Btn1", Type = ControlType.Button, CanvasLeft = 10, CanvasTop = 10, Width = 80, Height = 30 };
        var btn2 = new AstNode { Id = "b2", Name = "", Type = ControlType.Button, CanvasLeft = 110, CanvasTop = 50, Width = 100, Height = 40 };
        var btn3 = new AstNode { Id = "b3", Name = "Btn3", Type = ControlType.Button };
        var innerPanel = new AstNode { Id = "sp1", Name = "Stack1", Type = ControlType.StackPanel, Children = [btn2, btn3] };
        var root = new AstNode { Id = "root", Name = "Root", Type = ControlType.Canvas, Children = [btn1, innerPanel] };

        // Find / Parent / Flatten / Ancestors
        AstTreeOperations.FindNodeById(root, "b3").Should().Be(btn3);
        AstTreeOperations.FindNodeById(root, "missing").Should().BeNull();
        AstTreeOperations.FindParentNode(root, "root").Should().BeNull();
        AstTreeOperations.FindParentNode(root, "b3").Should().Be(innerPanel);
        AstTreeOperations.FindParentNode(root, "missing").Should().BeNull();
        AstTreeOperations.Flatten(root).Should().HaveCount(5);
        AstTreeOperations.GetAncestors(root, "b3").Select(n => n.Id).Should().Equal("root", "sp1");
        AstTreeOperations.GetAncestors(root, "missing").Should().BeEmpty();

        // AddChild (root with valid/out-of-range index, deep add, missing parent)
        var extra = new AstNode { Id = "extra", Name = "Extra", Type = ControlType.TextBox };
        AstTreeOperations.AddChild(root, "root", extra, 0).Children[0].Id.Should().Be("extra");
        AstTreeOperations.AddChild(root, "sp1", extra, 99).Should().NotBeNull();
        AstTreeOperations.AddChild(root, "missing", extra).Should().BeEquivalentTo(root);

        // ReorderChild edge branches
        AstTreeOperations.ReorderChild(root, "missing", "b2", 0).Should().BeSameAs(root);
        AstTreeOperations.ReorderChild(root, "sp1", "missing", 0).Should().BeSameAs(root);
        AstTreeOperations.ReorderChild(root, "sp1", "b2", 0).Should().BeSameAs(root);
        var reordered = AstTreeOperations.ReorderChild(root, "sp1", "b2", 5);
        AstTreeOperations.FindNodeById(reordered, "sp1")!.Children[1].Id.Should().Be("b2");

        // RemoveChild root throws + deep remove
        Action removeRoot = () => AstTreeOperations.RemoveChild(root, "root");
        removeRoot.Should().Throw<InvalidOperationException>();
        AstTreeOperations.FindNodeById(AstTreeOperations.RemoveChild(root, "b3"), "b3").Should().BeNull();

        // MoveChild guards and valid move
        Action moveRoot = () => AstTreeOperations.MoveChild(root, "root", "sp1");
        moveRoot.Should().Throw<InvalidOperationException>();
        Action moveSelf = () => AstTreeOperations.MoveChild(root, "sp1", "sp1");
        moveSelf.Should().Throw<InvalidOperationException>();
        Action moveMissing = () => AstTreeOperations.MoveChild(root, "missing", "root");
        moveMissing.Should().Throw<InvalidOperationException>();
        Action moveCycle = () => AstTreeOperations.MoveChild(root, "sp1", "b3");
        moveCycle.Should().Throw<InvalidOperationException>();
        var moved = AstTreeOperations.MoveChild(root, "b3", "root", 0);
        moved.Children[0].Id.Should().Be("b3");

        // CloneSubtree (with empty Name and null CanvasLeft/Top)
        var clonedUnnamed = AstTreeOperations.CloneSubtree(innerPanel, 15);
        clonedUnnamed.Name.Should().Be("Stack1_Copy");
        clonedUnnamed.Children[0].Name.Should().StartWith("Control_");
        clonedUnnamed.Children[0].CanvasLeft.Should().Be(110);

        // AlignNodes all 6 modes + <2 guards
        AstTreeOperations.AlignNodes(root, ["b1"], NodeAlignmentType.AlignLeft).Should().BeSameAs(root);
        AstTreeOperations.AlignNodes(root, ["b1", "root"], NodeAlignmentType.AlignLeft).Should().BeSameAs(root);
        foreach (var align in Enum.GetValues<NodeAlignmentType>())
        {
            var aligned = AstTreeOperations.AlignNodes(root, ["b1", "b2", "b3"], align);
            aligned.Should().NotBeNull();
        }

        // DistributeNodes horizontal + vertical + <3 guards
        AstTreeOperations.DistributeNodes(root, ["b1", "b2"], true).Should().BeSameAs(root);
        AstTreeOperations.DistributeNodes(root, ["b1", "b2", "root"], true).Should().BeSameAs(root);
        var hDist = AstTreeOperations.DistributeNodes(root, ["b1", "b2", "b3"], true);
        hDist.Should().NotBeNull();
        var vDist = AstTreeOperations.DistributeNodes(root, ["b1", "b2", "b3"], false);
        vDist.Should().NotBeNull();

        // ClampCoordinates
        AstTreeOperations.ClampCoordinates(-5, 999, 50, 30, 400, 300).Should().Be((0, 290));
        AstTreeOperations.ClampCoordinates(10, 10, 50, 30, 5, 5).Should().Be((0, 0));
    }

    [Fact]
    public void AstValidatorAndValidationModels_ShouldCoverAllRulesAndSeverities()
    {
        ValidationResult.Success.IsValid.Should().BeTrue();
        var warnOnly = new ValidationResult([new ValidationError("W01", "warn", Severity: ValidationSeverity.Warning)]);
        warnOnly.IsValid.Should().BeTrue();
        warnOnly.Warnings.Should().HaveCount(1);
        warnOnly.Errors.Should().BeEmpty();

        var badChild = new AstNode
        {
            Id = "dup",
            Name = "123InvalidName",
            Type = ControlType.Button,
            Width = -10,
            Height = -5,
            Children = [new AstNode { Id = "dup", Name = "Ok", Type = ControlType.TextBox }],
            Bindings =
            [
                new BindingDefinition("", ""),
                new BindingDefinition("SelectedDate", "1BadProp", CustomDataType: "int"),
                new BindingDefinition("NonExistentProp", "ValidProp")
            ],
            Events =
            [
                new EventMappingDefinition("", ""),
                new EventMappingDefinition("Click", "9BadCmd")
            ]
        };

        var invalidDoc = new FormDocument
        {
            ViewClassName = "",
            ViewModelClassName = "9BadVM",
            Events =
            [
                new EventMappingDefinition("", ""),
                new EventMappingDefinition("Loaded", "1BadFormCmd")
            ],
            RootNode = new AstNode { Id = "root", Name = "Root", Type = ControlType.Canvas, Children = [badChild] }
        };

        var res = AstValidator.ValidateDocument(invalidDoc);
        res.IsValid.Should().BeFalse();
        res.Errors.Select(e => e.ErrorCode).Should().Contain(["AFG001", "AFG004", "AFG301", "AFG302", "AFG303", "AFG101", "AFG102", "AFG103", "AFG104", "AFG105", "AFG201", "AFG202", "AFG203", "AFG204", "AFG205"]);

        var invalidDoc2 = new FormDocument
        {
            ViewClassName = "9BadView",
            ViewModelClassName = ""
        };
        AstValidator.ValidateDocument(invalidDoc2).Errors.Select(e => e.ErrorCode).Should().Contain(["AFG002", "AFG003"]);
        AstValidator.IsValidCSharpIdentifier("   ").Should().BeFalse();
    }

    [Fact]
    public void LogicServiceAggregator_ShouldGroupDeduplicateAndPreserveOutputPaths()
    {
        var n1 = new AstNode
        {
            Id = "l1", Name = "MathSvc", Type = ControlType.LogicFunction, Text = "Add",
            OutputPath = @"Services\Math\", TargetNamespace = "MyApp.Logic", TargetLanguage = TargetLanguage.CSharp,
            LogicFunction = new LogicFunctionDefinition { Name = "Calc", ReturnType = "int" }
        };
        var n2 = new AstNode
        {
            Id = "l2", Name = "MathSvc", Type = ControlType.LogicFunction,
            OutputPath = "Services/Math", TargetNamespace = "MyApp.Logic", TargetLanguage = TargetLanguage.CSharp,
            LogicFunction = new LogicFunctionDefinition { Name = "Calc", ReturnType = "int" }
        };
        var n3 = new AstNode { Id = "l3", Name = "", Type = ControlType.LogicFunction, Text = "" };

        var doc = new FormDocument
        {
            RootNamespace = "MyApp",
            LogicServices =
            [
                new LogicServiceDefinition
                {
                    ServiceName = "MathSvc",
                    Namespace = "MyApp.Logic",
                    Language = TargetLanguage.CSharp,
                    Functions = [new LogicFunctionDefinition { Name = "Calc", ReturnType = "int" }]
                }
            ],
            RootNode = new AstNode { Id = "root", Type = ControlType.Canvas, Children = [n1, n2, n3] }
        };

        var aggregated = LogicServiceAggregator.AggregateFromDocument(doc);
        aggregated.Should().Contain(s => s.ServiceName == "MathSvc" && s.Functions.Any(f => f.Name == "Calc_2"));
        aggregated.Should().Contain(s => s.ServiceName == "LogicService" && s.Functions[0].Name == "Execute");

        LogicServiceAggregator.AggregateFromNodes([new AstNode { Type = ControlType.Button }]).Should().BeEmpty();
        var emptyRoot = new AstNode { Id = "r", Type = ControlType.Canvas };
        LogicServiceAggregator.AggregateWithOutputPath(emptyRoot).Should().BeEmpty();

        var withOutPath = LogicServiceAggregator.AggregateWithOutputPath(doc.RootNode, "Default.Ns");
        withOutPath.Should().Contain(x => x.OutputPath == "Services/Math" && x.Service.Functions.Any(f => f.Name == "Calc_2"));
        withOutPath.Should().Contain(x => x.OutputPath == string.Empty && x.Service.Functions[0].Name == "Execute");
    }

    [Fact]
    public void SerializationAndAstRootModels_ShouldCoverNullsRoundtripsAndDerivedProperties()
    {
        Action nullDoc = () => AfgSerializer.DeserializeDocument("null");
        nullDoc.Should().Throw<JsonException>();
        Action nullNode = () => AfgSerializer.DeserializeNode("null");
        nullNode.Should().Throw<JsonException>();

        var node = new AstNode
        {
            Name = "Panel",
            Type = ControlType.DockPanel,
            Children = [new AstNode { Name = "Btn", Type = ControlType.Button }]
        };
        node.IsContainer.Should().BeTrue();
        node.Children[0].IsContainer.Should().BeFalse();
        var json = AfgSerializer.SerializeNode(node);
        AfgSerializer.DeserializeNode(json).Name.Should().Be("Panel");
        node.CloneWithNewId().Id.Should().NotBe(node.Id);

        var d1 = FormDocument.CreateDefault("LoginView");
        d1.ViewModelClassName.Should().Be("LoginViewModel");
        d1.GenerateCodeBehindFields.Should().BeTrue();
        var d2 = FormDocument.CreateDefault("Home");
        d2.ViewModelClassName.Should().Be("HomeViewModel");

        var p1 = FormProjectDefinition.FromSingleDocument(d1 with { ProjectName = "CustomProj" });
        p1.ProjectName.Should().Be("CustomProj");
        var p2 = FormProjectDefinition.FromSingleDocument(d1 with { ProjectName = null });
        p2.ProjectName.Should().Be("LoginApp");
        var p3 = FormProjectDefinition.FromSingleDocument(d2 with { ProjectName = null });
        p3.ProjectName.Should().Be("HomeApp");

        new LogicServiceDefinition { ServiceName = "OrderService" }.InterfaceName.Should().Be("IOrderService");
        new LogicServiceDefinition { ServiceName = "IOrderService" }.InterfaceName.Should().Be("IOrderService");
        new LogicServiceDefinition { ServiceName = "I" }.InterfaceName.Should().Be("II");
    }
}
