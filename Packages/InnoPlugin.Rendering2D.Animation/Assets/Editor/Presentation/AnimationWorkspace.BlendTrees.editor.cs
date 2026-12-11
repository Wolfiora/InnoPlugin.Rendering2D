using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using InnoEditor.Interactions;

using DockEdge = Avalonia.Controls.Dock;

namespace Inno.Plugin.Rendering2D.Animation;

internal sealed partial class AnimationWorkspace
{
    private Guid m_treeID;

    private Control ParameterEditor(
        EditorDocumentContext document,
        string revision,
        Control values
    ) {
        var name = new TextBox { PlaceholderText = "Parameter name", MinWidth = 160 };
        var boolean = new CheckBox { Content = "Default true" };
        NumericUpDown number = DecimalField(0, -100_000);
        var form = new StackPanel { Spacing = SECTION_SPACING };
        form.Children.AddRange([
            name,
            Row(
                boolean,
                Button("Add Boolean", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.AddBoolean,
                    name = name.Text ?? string.Empty,
                    value = boolean.IsChecked == true
                }))
            ),
            Row(
                number,
                Button("Add Float", () => SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = SpriteAnimatorEditKind.AddFloat,
                    name = name.Text ?? string.Empty,
                    floatValue = (float)(number.Value ?? 0)
                }))
            )
        ]);
        var add = new Button
        {
            Content = "+",
            Flyout = new Flyout { Content = form }
        };
        AutomationProperties.SetName(add, "Add parameter");
        AutomationProperties.SetName(number, "Default float");
        ToolTip.SetTip(add, "Add parameter");
        var header = new DockPanel();
        DockPanel.SetDock(add, DockEdge.Right);
        header.Children.Add(add);
        header.Children.Add(SectionTitle("Parameters"));
        return new StackPanel { Spacing = SECTION_SPACING, Children = { header, values } };
    }

    private Control BlendTrees(
        EditorDocumentContext document,
        SpriteAnimatorController2D controller
    ) {
        string revision = AnimationDocuments.Revision(document);
        SpriteBlendTree2D? tree = controller.FindBlendTree(m_treeID);
        ComboBox trees = Picker(
            "Blend Tree",
            controller.blendTrees.Select(item => new Choice<Guid>(item.id, item.name))
                .Prepend(new Choice<Guid>(Guid.Empty, "New Blend Tree")),
            tree?.id ?? Guid.Empty
        );
        trees.SelectionChanged += (
            _,
            _
        ) =>
        {
            if (Picked(trees) is Guid id && m_treeID != id)
            {
                SubmitNavigation(document, revision, () =>
                {
                    m_treeID = id;
                    m_revision = null;
                    Refresh();
                });
            }
        };
        var name = new TextBox { Text = tree?.name, PlaceholderText = "Blend Tree name", MinWidth = 160 };
        Choice<Guid>[] parameters = controller.parameters.Where(item => item.isFloat)
            .Select(item => new Choice<Guid>(item.id, item.name))
            .ToArray();
        ComboBox parameter = Picker("Float parameter", parameters, tree?.parameterID ?? parameters.FirstOrDefault()?.value ?? Guid.Empty);
        Choice<Guid>[] clips = controller.clips.Select(item => new Choice<Guid>(item.id, item.name)).ToArray();
        var fields = new StackPanel { Spacing = 6 };
        List<(ComboBox clip, NumericUpDown threshold, Control row)> children = [];

        void AddRow(
            Guid clipID,
            float threshold
        ) {
            ComboBox clip = Picker("Motion clip", clips, clipID);
            NumericUpDown value = DecimalField(threshold, -100_000);
            WrapPanel row = Row(clip, FieldLabel("Threshold", value), value);
            row.Children.Add(
                Button("Remove", () =>
                {
                    children.RemoveAll(item => item.row == row);
                    fields.Children.Remove(row);
                })
            );
            children.Add((clip, value, row));
            fields.Children.Add(row);
        }
        foreach (SpriteBlendChild2D child in tree?.children ?? [])
        {
            AddRow(child.clipID, child.threshold);
        }
        Button addChild = Button("Add Motion", () =>
        {
            float next = children.Count == 0 ? 0 : (float)children.Max(item => item.threshold.Value ?? 0) + 1;
            AddRow(clips[0].value, next);
        });
        addChild.IsEnabled = clips.Length > 0;
        Button save = Button(tree is null ? "Create Blend Tree" : "Apply Changes", () =>
        {
            if (SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                {
                    kind = tree is null ? SpriteAnimatorEditKind.AddBlendTree : SpriteAnimatorEditKind.EditBlendTree,
                    motionID = tree?.id ?? Guid.Empty,
                    name = name.Text ?? string.Empty,
                    parameterID = Picked(parameter) ?? Guid.Empty,
                    blendChildren = children.Select(item => new SpriteBlendChild2D
                    {
                        clipID = Picked(item.clip) ?? Guid.Empty,
                        threshold = (float)(item.threshold.Value ?? 0)
                    }).ToArray()
                }) && tree is null
            ) {
                m_treeID = AnimationDocuments.Read<SpriteAnimatorController2D>(document).blendTrees[^1].id;
            }
        });
        save.IsEnabled = parameters.Length > 0;
        WrapPanel edits = Row(addChild, save);
        if (tree is not null)
        {
            edits.Children.Add(
                Button("Delete Blend Tree", () =>
                {
                    if (SubmitGraphEdit(document, revision, new SpriteAnimatorEdit
                        {
                            kind = SpriteAnimatorEditKind.DeleteBlendTree,
                            motionID = tree.id
                        })
                    ) {
                        m_treeID = Guid.Empty;
                    }
                })
            );
        }
        var defaults = new StackPanel { Spacing = SECTION_SPACING };
        foreach (SpriteAnimatorParameter2D item in controller.parameters)
        {
            string value = item.isFloat ? $"{item.defaultFloat:0.###}" : item.defaultValue.ToString();
            string type = item.isFloat ? "Float" : "Boolean";
            defaults.Children.Add(Hint($"{item.name} · {type} · {value}"));
        }

        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                trees,
                Row(name, parameter),
                Hint(
                    parameters.Length > 0
                    ? "Define the clips and thresholds for this float parameter."
                    : "Create a float parameter to author a Blend Tree."
                ),
                fields,
                edits,
                ParameterEditor(document, revision, defaults)
            }
        };
    }
}
