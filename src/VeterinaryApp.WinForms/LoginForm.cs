using VeterinaryApp.Application.Auth;

namespace VeterinaryApp.WinForms;

public sealed class LoginForm : Form
{
    private readonly IAuthService _authService;
    private readonly Label _hintLabel = new()
    {
        AutoSize = true,
        ForeColor = Color.DimGray,
        MaximumSize = new Size(300, 0),
        Text = "Admin: admin / Admin123!\r\nDemo: reception.demo, vet.vega, readonly.demo / Demo123!"
    };
    private readonly TextBox _usernameTextBox = new() { Width = 220, Text = "admin" };
    private readonly TextBox _passwordTextBox = new() { Width = 220, UseSystemPasswordChar = true, Text = "Admin123!" };
    private readonly Label _messageLabel = new() { AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _loginButton = new() { Text = "Ingresar", Width = 100 };

    public LoginForm(IAuthService authService)
    {
        _authService = authService;
        Text = "Sistema veterinario - Ingreso";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(360, 250);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            RowCount = 6,
            ColumnCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = "Usuario", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        layout.Controls.Add(_usernameTextBox, 1, 0);
        layout.Controls.Add(new Label { Text = "Contraseña", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layout.Controls.Add(_passwordTextBox, 1, 1);
        layout.Controls.Add(_messageLabel, 0, 2);
        layout.SetColumnSpan(_messageLabel, 2);
        layout.Controls.Add(_hintLabel, 0, 3);
        layout.SetColumnSpan(_hintLabel, 2);
        layout.Controls.Add(_loginButton, 1, 4);

        Controls.Add(layout);
        AcceptButton = _loginButton;
        _loginButton.Click += async (_, _) => await TryLoginAsync();
    }

    private async Task TryLoginAsync()
    {
        _loginButton.Enabled = false;
        _messageLabel.Text = string.Empty;
        try
        {
            var result = await _authService.LoginAsync(_usernameTextBox.Text, _passwordTextBox.Text);
            if (!result.Succeeded)
            {
                _messageLabel.Text = result.ErrorMessage;
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        finally
        {
            _loginButton.Enabled = true;
        }
    }
}
