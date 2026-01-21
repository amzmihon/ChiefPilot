# Contributing to ChiefPilot

First off, thank you for considering contributing to ChiefPilot! ??

## ?? Quick Start for Contributors

### Prerequisites

- **Windows 10/11** (x64)
- **Visual Studio 2022** (17.8+) with:
  - .NET Desktop Development workload
  - Windows App SDK C# Templates
- **.NET 9 SDK**
- **Git**

### Setting Up Development Environment

```bash
# Clone the repository
git clone https://github.com/amzmihon/ChiefPilot.git
cd ChiefPilot

# Restore NuGet packages
dotnet restore

# Build the project
dotnet build -c Debug -p:Platform=x64

# Run
dotnet run
```

### Getting the AI Model

The BitNet model is not included in the repository due to size (~1.1 GB). You need to:

1. Download `ggml-model-i2_s.gguf` from the BitNet releases
2. Place it in `Engine/BitNet/models/bitnet-b1.58-2B-4T-gguf/`

## ?? How to Contribute

### Reporting Bugs

1. Check if the bug has already been reported in [Issues](https://github.com/amzmihon/ChiefPilot/issues)
2. If not, create a new issue with:
   - Clear title and description
   - Steps to reproduce
   - Expected vs actual behavior
   - System info (OS version, CPU, RAM)
   - Screenshots if applicable

### Suggesting Features

1. Check existing [Issues](https://github.com/amzmihon/ChiefPilot/issues) for similar suggestions
2. Create a new issue with the `enhancement` label
3. Describe the feature and its benefits
4. Include mockups/examples if possible

### Pull Requests

1. Fork the repository
2. Create a feature branch: `git checkout -b feature/amazing-feature`
3. Make your changes
4. Test thoroughly
5. Commit with clear messages: `git commit -m "Add amazing feature"`
6. Push to your fork: `git push origin feature/amazing-feature`
7. Open a Pull Request

## ??? Project Structure

```
ChiefPilot/
??? Models/          # Data models (ChatMessage, etc.)
??? Pages/           # WinUI 3 XAML pages
??? Services/        # Core services (BitNet, Settings, Engine)
??? ViewModels/      # MVVM ViewModels
??? Engine/          # BitNet inference engine files
??? Assets/          # Icons and images
```

## ?? Code Style Guidelines

### C# Style

- Use `var` when the type is obvious
- PascalCase for public members
- _camelCase for private fields
- Async methods should end with `Async`
- Use nullable reference types (`?`)

### XAML Style

- Use `x:Name` for elements referenced in code-behind
- Group related properties
- Use `{ThemeResource}` for colors
- Follow Windows 11 design guidelines

### Example

```csharp
public sealed partial class ChatPage : Page
{
    private readonly ChatViewModel _viewModel;
    private bool _isLoading;

    public ChatPage()
    {
        InitializeComponent();
        _viewModel = new ChatViewModel();
    }

    private async Task SendMessageAsync()
    {
        if (_isLoading) return;
        
        _isLoading = true;
        try
        {
            await _viewModel.SendMessageAsync(MessageInput.Text);
        }
        finally
        {
            _isLoading = false;
        }
    }
}
```

## ?? Testing

Before submitting a PR:

1. Build successfully: `dotnet build -c Debug -p:Platform=x64`
2. Test the portable build: `.\build-portable.bat`
3. Verify all features work
4. Test on a clean Windows installation if possible

## ?? License

By contributing, you agree that your contributions will be licensed under the MIT License.

## ?? Thank You!

Your contributions make ChiefPilot better for everyone. Thank you for being part of this project!

---

**Questions?** Open an issue or reach out to [@amzmihon](https://github.com/amzmihon)
