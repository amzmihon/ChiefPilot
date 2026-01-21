<p align="center">
  <img src="Assets/chiefpilot-banner.png" alt="ChiefPilot Banner" width="800"/>
</p>

<h1 align="center">?? ChiefPilot</h1>

<p align="center">
  <strong>Your Local AI Assistant Powered by BitNet b1.58 2B4T</strong>
</p>

<p align="center">
  <a href="#features">Features</a> •
  <a href="#installation">Installation</a> •
  <a href="#architecture">Architecture</a> •
  <a href="#configuration">Configuration</a> •
  <a href="#credits">Credits</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet" alt=".NET 9"/>
  <img src="https://img.shields.io/badge/WinUI-3.0-0078D4?style=for-the-badge&logo=windows" alt="WinUI 3"/>
  <img src="https://img.shields.io/badge/BitNet-b1.58%202B4T-FF6B6B?style=for-the-badge" alt="BitNet"/>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-00A4EF?style=for-the-badge&logo=windows" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/License-MIT-green?style=for-the-badge" alt="MIT License"/>
</p>

---

## ?? Overview

**ChiefPilot** is a professional-grade, privacy-first AI assistant that runs entirely on your local machine. Built with modern Windows 11 UI (WinUI 3 with Mica Alt backdrop) and powered by Microsoft's revolutionary **BitNet b1.58 2B4T** 1-bit quantization technology, it delivers impressive AI capabilities without requiring a GPU or internet connection.

> ?? **Vibe Coded with GitHub Copilot** - This entire application was developed through collaborative AI-assisted programming with GitHub Copilot, showcasing the future of human-AI development workflows.

---

## ? Features

### ??? Modern Windows 11 UI
- **Mica Alt Backdrop** - Beautiful translucent window effects
- **Fluent Design System** - Native Windows 11 look and feel
- **Dark/Light/System Theme** - Automatic theme switching
- **Responsive Navigation** - Intuitive NavigationView with Chat, History, and Settings

### ?? Advanced AI Capabilities

#### Sampling Parameters
| Parameter | Description | Range |
|-----------|-------------|-------|
| **Temperature** | Controls randomness | 0.0 - 2.0 |
| **Top-K** | Limits vocabulary selection | 1 - 100 |
| **Top-P** | Nucleus sampling threshold | 0.0 - 1.0 |
| **Min-P** | Minimum probability cutoff | 0.0 - 1.0 |
| **TFS-Z** | Tail-free sampling | 0.0 - 1.0 |
| **Typical-P** | Typical sampling | 0.0 - 1.0 |

#### Mirostat Adaptive Sampling
- **Mirostat 1** - Original algorithm
- **Mirostat 2** - Improved version with better stability
- **Tau & Eta** - Fine-tune perplexity targets

#### Repetition Control
- Repeat Penalty (1.0 - 2.0)
- Frequency Penalty
- Presence Penalty
- Penalize Newlines option

### ? Performance Optimization

#### CPU Thread Management
- **Auto-detection** of CPU cores
- **Optimized for AMD Ryzen** (tested on Ryzen 7 5700G)
- **Configurable thread count** (1-32 threads)
- **Context size control** (512 - 8192 tokens)

#### Real-time System Monitor
- CPU usage percentage
- RAM utilization
- GPU/iGPU monitoring (where available)

### ?? Security Features

| Feature | Description |
|---------|-------------|
| **API Key Management** | Secure storage for API credentials |
| **Password Protection** | Lock app with password |
| **Local Processing** | All data stays on your machine |
| **No Telemetry** | Zero data collection |

### ?? Voice & Language

- **Speech-to-Text (STT)** - Voice input support
- **Text-to-Speech (TTS)** - AI responds with natural voice
- **Voice Activation** - Wake word: "Hey ChiefPilot"
- **Multi-language Support** - Configurable language settings

### ?? Advanced Input Features

- **Image Upload** - Vision analysis capabilities
- **File Upload** - Document context support
- **Terminal Access** - Execute commands (use carefully)
- **Screen Access** - View and control apps (use carefully)

### ?? Portable Deployment

- **Self-contained** - .NET 9 runtime included
- **Zero installation** - Just extract and run
- **Auto-manages AI server** - BitNet server starts/stops automatically
- **Works offline** - No internet required after setup

---

## ??? Installation

> ?? **For detailed step-by-step instructions, see [QUICKSTART.md](QUICKSTART.md)**

### Quick Start (3 Steps)

#### Step 1: Download ChiefPilot
Download the latest release from [Releases](https://github.com/amzmihon/ChiefPilot/releases) and extract it.

#### Step 2: Download the AI Model ?? REQUIRED

The BitNet model (~1.1 GB) is **required** but not included in the repository.

?? **[Download ggml-model-i2_s.gguf from Hugging Face](https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/blob/main/ggml-model-i2_s.gguf)**

**Direct download:**
```
https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/resolve/main/ggml-model-i2_s.gguf
```

#### Step 3: Place the Model File

Put the downloaded `ggml-model-i2_s.gguf` file here:

```
ChiefPilot/
??? Engine/
    ??? BitNet/
        ??? models/
            ??? bitnet-b1.58-2B-4T-gguf/
                ??? ggml-model-i2_s.gguf  ? PUT IT HERE!
```

**PowerShell command:**
```powershell
mkdir -Force "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf"
move ggml-model-i2_s.gguf "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf\"
```

#### Step 4: Run!

Double-click `ChiefPilot.exe` - that's it! ??

The app will automatically start the AI server and connect.

### System Requirements

| Component | Minimum | Recommended |
|-----------|---------|-------------|
| **OS** | Windows 10 (1809) | Windows 11 |
| **CPU** | x64 processor | AMD Ryzen 7 / Intel Core i7 |
| **RAM** | 8 GB | 16 GB |
| **Storage** | 2 GB | 4 GB (with model) |
| **GPU** | Not required | - |

### Building from Source

```bash
# Clone the repository
git clone https://github.com/amzmihon/ChiefPilot.git
cd ChiefPilot

# Download the model (see Step 2 above)

# Restore packages
dotnet restore

# Build
dotnet build -c Debug -p:Platform=x64

# Run
dotnet run
```

### Creating Portable Package

```bash
# Use the build script
.\build-portable.bat

# Or manually
msbuild /t:Build /p:Configuration=Debug /p:Platform=x64 /p:SelfContained=true
xcopy "bin\x64\Debug\net9.0-windows10.0.22621.0\win-x64\*" "ChiefPilot-Portable\" /E /I /Y
```

---

## ??? Architecture

```
ChiefPilot/
??? ?? Assets/                    # App icons and images
??? ?? Engine/                    # BitNet inference engine
?   ??? llama-server.exe         # Llama.cpp server
?   ??? ggml.dll                 # GGML backend
?   ??? llama.dll                # Llama library
?   ??? ?? BitNet/models/        # AI model files (.gguf)
??? ?? Models/                    # Data models
?   ??? ChatMessage.cs
??? ?? Pages/                     # UI Pages
?   ??? ChatPage.xaml(.cs)       # Main chat interface
?   ??? HistoryPage.xaml(.cs)    # Chat history
?   ??? SettingsPage.xaml(.cs)   # All settings (1000+ lines!)
??? ?? Services/                  # Core services
?   ??? BitNetService.cs         # AI communication
?   ??? EngineManager.cs         # Server lifecycle
?   ??? SettingsService.cs       # Settings persistence
??? ?? ViewModels/                # MVVM ViewModels
?   ??? ChatViewModel.cs
??? App.xaml(.cs)                 # Application entry
??? MainWindow.xaml(.cs)          # Main window shell
??? ChiefPilot.csproj            # Project file
```

### Key Components

| Component | Purpose |
|-----------|---------|
| **EngineManager** | Manages BitNet server lifecycle with Windows Job Objects for clean termination |
| **BitNetService** | HTTP client for llama-server API communication |
| **SettingsService** | JSON-based settings with 50+ configurable options |
| **ChatViewModel** | Observable collection for real-time chat updates |

---

## ?? Configuration

### Settings Location
```
%LOCALAPPDATA%\ChiefPilot\settings.json
```

### Key Settings

```json
{
  "BotName": "ChiefPilot",
  "Temperature": 0.7,
  "TopK": 40,
  "TopP": 0.95,
  "ThreadCount": 8,
  "MaxTokens": 2048,
  "ContextSize": 2048,
  "ServerUrl": "http://127.0.0.1:9999"
}
```

### Server Configuration

The BitNet server runs on:
- **Host:** 127.0.0.1 (localhost only)
- **Port:** 9999
- **Protocol:** HTTP REST API
- **Endpoints:** `/completion`, `/health`

---

## ?? Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Enter` | Send message |
| `Ctrl+Enter` | Send message |
| `Shift+Enter` | New line |

---

## ?? Credits & Acknowledgments

### ????? Developer

<table>
  <tr>
    <td align="center">
      <a href="https://github.com/amzmihon">
        <img src="https://github.com/amzmihon.png" width="100px;" alt="amzmihon"/>
        <br />
        <sub><b>amzmihon</b></sub>
      </a>
      <br />
      <sub>Lead Developer & Architect</sub>
    </td>
  </tr>
</table>

### ?? Developed with GitHub Copilot

This application was **vibe coded** with **GitHub Copilot** - showcasing the power of AI-assisted development. The entire codebase, from the WinUI 3 interface to the complex EngineManager with Windows Job Objects, was crafted through collaborative human-AI programming.

> *"The future of software development is not AI replacing developers, but AI empowering developers to build faster and better."*

### ?? Special Thanks

#### Microsoft
- **BitNet** - Revolutionary 1-bit quantization technology
- **BitNet b1.58 2B4T** - The efficient 2-billion parameter model
- **.NET 9** - Modern, fast, cross-platform framework
- **WinUI 3** - Beautiful Windows 11 native UI
- **GitHub Copilot** - AI pair programmer

#### Open Source Community
- **llama.cpp** - Efficient C++ inference engine
- **GGML** - Tensor library for machine learning

---

## ?? License

```
MIT License

Copyright (c) 2024-2025 amzmihon

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

---

## ?? Links

- [GitHub Repository](https://github.com/amzmihon/ChiefPilot)
- [BitNet by Microsoft](https://github.com/microsoft/BitNet)
- [llama.cpp](https://github.com/ggerganov/llama.cpp)

---

<p align="center">
  <strong>Built with ?? by amzmihon</strong>
  <br>
  <sub>Powered by Microsoft BitNet b1.58 2B4T | Vibe Coded with GitHub Copilot</sub>
</p>
