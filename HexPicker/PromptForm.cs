namespace HexPicker;

/// <summary>Minimal single-line text prompt.</summary>
internal sealed class PromptForm : Form
{
    private readonly TextBox _input;

    private PromptForm(string title, string label, string initial)
    {
        Text = title;
        Icon = AppIcon.Window;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(360, 120);

        var lbl = new Label { Text = label, AutoSize = true, Location = new Point(12, 14) };
        _input = new TextBox { Text = initial, Location = new Point(12, 36), Width = 336 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(192, 78), Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(273, 78), Width = 75 };

        Controls.AddRange(new Control[] { lbl, _input, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }

    /// <summary>Returns the entered text, or null if cancelled.</summary>
    public static string? Ask(IWin32Window? owner, string title, string label, string initial)
    {
        using var form = new PromptForm(title, label, initial);
        return form.ShowDialog(owner) == DialogResult.OK ? form._input.Text.Trim() : null;
    }
}
