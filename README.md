<p align="center">
  <img src="Assets/chiefpilot-banner.png" alt="ChiefPilot Banner" width="800"/>
</p>

<h1 align="center">ChiefPilot</h1>

<p align="center">
  <strong>Your Local AI Assistant Powered by BitNet b1.58 2B4T</strong>
</p>

<p align="center">
  <a href="#-quick-download">Download</a> &bull;
  <a href="#-features">Features</a> &bull;
  <a href="#-external-llm-support">External LLM</a> &bull;
  <a href="#%EF%B8%8F-built-in-tools--smart-router">Tools</a> &bull;
  <a href="#-installation">Installation</a> &bull;
  <a href="#-troubleshooting">Troubleshooting</a> &bull;
  <a href="#-credits">Credits</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&amp;logo=dotnet" alt=".NET 9"/>
  <img src="https://img.shields.io/badge/BitNet-b1.58%202B4T-FF6B6B?style=for-the-badge" alt="BitNet"/>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-00A4EF?style=for-the-badge&amp;logo=windows" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/License-MIT-green?style=for-the-badge" alt="MIT License"/>
</p>

<p align="center">
  <sub>Powered by Microsoft BitNet b1.58 2B4T | Vibe Coded with GitHub Copilot</sub>
</p>

---

## Overview

**ChiefPilot** is a powerful desktop AI assistant that runs entirely on your local machine. Built with modern Windows 11 UI (WinUI 3 with Mica Alt backdrop) and powered by Microsoft's revolutionary **BitNet b1.58 2B4T** 1-bit quantization technology, it delivers impressive AI capabilities without requiring a GPU or internet connection.

> **Vibe Coded with GitHub Copilot** - This entire application was developed through collaborative AI-assisted programming with GitHub Copilot, showcasing the future of human-AI development workflows.

<p align="center">
  <img src="media/how%20to%20start%20the%20ChiefPilot.png" alt="ChiefPilot Main Interface" width="700"/>
  <br>
  <em>ChiefPilot running on Windows 11 with Mica backdrop</em>
</p>

---

## Quick Download

> **One-click download, extract, and run - No installation required!**

| Download | Description |
|----------|-------------|
| [**OneDrive (Portable)**](https://1drv.ms/u/s!AolBzplxAIDOGegYAfHlWV4mDgII52?e=rCw3yF) | **Recommended** - Ready-to-run portable package with all dependencies |
| [**GitHub Releases**](https://github.com/amzmihon/ChiefPilot/releases) | Source code and release notes |

### What's Included in the Portable Package

- **ChiefPilot Application** - Main WinUI 3 application
- **.NET 9 Runtime** - Self-contained, no separate installation needed
- **All VC++ Runtime DLLs** - Bundled for portability
- **BitNet AI Engine** - llama-server for local inference
- **AI Model** - Download separately (~1.1 GB) - See Installation section

---

## Screenshots

### Main Chat Interface
<p align="center">
  <img src="media/how%20to%20start%20the%20ChiefPilot.png" alt="Chat Interface" width="700"/>
</p>

### Settings and Configuration
<p align="center">
  <img src="media/Features%20settings-1.png" alt="Settings Page 1" width="400"/>
  <img src="media/Features%20settings-2.png" alt="Settings Page 2" width="400"/>
</p>

<p align="center">
  <img src="media/Features%20settings-3.png" alt="Settings Page 3" width="400"/>
  <img src="media/Features%20settings-4.png" alt="Settings Page 4" width="400"/>
</p>

<p align="center">
  <img src="media/Features%20settings-5.png" alt="Settings Page 5" width="400"/>
  <img src="media/Features%20settings-6.png" alt="Settings Page 6" width="400"/>
</p>

### File and Photo Upload Options
<p align="center">
  <img src="media/photos%20and%20files%20add%20options.png" alt="Upload Options" width="500"/>
</p>

### Tested in Windows Sandbox (Portable Verification)
<p align="center">
  <img src="media/testing%20in%20the%20Windows%20Sandbox.png" alt="Windows Sandbox Test" width="700"/>
  <br>
  <em>100% portable - works on clean Windows without any installation!</em>
</p>

### Performance on Intel i7-13700KF
<p align="center">
  <img src="media/intel(R)%20i7-13700KF.jpeg" alt="Intel i7-13700KF Performance" width="500"/>
</p>

---

## Features

### Modern Windows 11 UI
- **Mica Alt Backdrop** - Beautiful translucent window effects
- **Fluent Design System** - Native Windows 11 look and feel
- **Dark/Light/System Theme** - Automatic theme switching
- **Responsive Navigation** - Intuitive NavigationView with Chat, History, and Settings

### Advanced AI Capabilities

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
- **Tau and Eta** - Fine-tune perplexity targets

#### Repetition Control
- Repeat Penalty (1.0 - 2.0)
- Frequency Penalty
- Presence Penalty
- Penalize Newlines option

### Performance Optimization

#### CPU Thread Management
- **Auto-detection** of CPU cores
- **Optimized for AMD Ryzen** (tested on Ryzen 7 5700G)
- **Intel Core i7** (tested on i7-13700KF)
- **Configurable thread count** (1-32 threads)
- **Context size control** (512 - 8192 tokens)

#### Real-time System Monitor
- CPU usage percentage
- RAM utilization
- GPU/iGPU monitoring (where available)

### Security Features

| Feature | Description |
|---------|-------------|
| **API Key Management** | Secure storage for API credentials |
| **Password Protection** | Lock app with password |
| **Local Processing** | All data stays on your machine |
| **No Telemetry** | Zero data collection |

### Voice and Language

- **Speech-to-Text (STT)** - Voice input support
- **Text-to-Speech (TTS)** - AI responds with natural voice
- **Voice Activation** - Wake word detection
- **Multi-language Support** - Configurable language settings

### Advanced Input Features

- **Image Upload** - Vision analysis capabilities
- **File Upload** - Document context support
- **Terminal Access** - Execute commands (use carefully)
- **Screen Access** - View and control apps (use carefully)

### Portable Deployment

- **Self-contained** - .NET 9 runtime included
- **Zero installation** - Just extract and run
- **Auto-manages AI server** - BitNet server starts/stops automatically
- **Works offline** - No internet required after setup

---

## External LLM Support

ChiefPilot supports both **local AI** (BitNet) and **cloud AI** providers, giving you the best of both worlds.

### Supported Providers

| Provider | API Endpoint | Default Model |
|----------|--------------|---------------|
| **Grok (xAI)** | `https://api.x.ai/v1/chat/completions` | `grok-3-mini` |
| **OpenAI** | `https://api.openai.com/v1/chat/completions` | `gpt-4o-mini` |
| **Anthropic** | `https://api.anthropic.com/v1/messages` | `claude-3-haiku` |
| **Custom** | Your endpoint | Your model |

### How to Enable External LLM

1. Go to **Settings** then **External LLM**
2. Toggle **Enable External LLM** to On
3. Select your provider or enter custom endpoint
4. Enter your API key
5. Test the connection

### External LLM vs Local BitNet

```mermaid
flowchart LR
    A[User Query] --> B{LLM Selection}
    B -->|Local| C[BitNet b1.58 2B4T]
    B -->|Cloud| D[External LLM API]
    C --> E[Local Processing]
    D --> F[Cloud Processing]
    E --> G[Response]
    F --> G
```

| Feature | Local BitNet | External LLM |
|---------|--------------|--------------|
| **Privacy** | 100% Local | Data sent to cloud |
| **Speed** | CPU dependent | Fast (cloud) |
| **Cost** | Free | API costs apply |
| **Offline** | Yes | No |
| **Capabilities** | 2B parameters | Varies (70B+) |

---

## Built-in Tools and Smart Router

ChiefPilot includes a sophisticated tool routing system that automatically detects query intent and routes to the appropriate handler.

### System Architecture

```mermaid
flowchart TB
    A[User Input] --> B[Smart Router]
    B --> C{Intent Detection}
    C -->|Math Query| D[Math Engine]
    C -->|Time/Date| E[DateTime Tools]
    C -->|System Info| F[System Tools]
    C -->|Web Search| G[Bing Search]
    C -->|Weather| H[Weather API]
    C -->|General| I[AI Model]
    D --> J[Response]
    E --> J
    F --> J
    G --> J
    H --> J
    I --> J
```

### Available Tools

| Tool | Trigger Examples | Description |
|------|------------------|-------------|
| `math` | "2^10", "sqrt(144)", "sin(45)" | Advanced calculator with functions |
| `time` | "What time is it?", "Current time" | Returns system time |
| `date` | "What's today's date?" | Returns current date |
| `day` | "What day is it?" | Returns day of week |
| `random` | "Random number 1-100" | Generates random numbers |
| `sysinfo` | "CPU info", "System specs" | Hardware information |
| `weather` | "Weather in Tokyo" | Current weather data |
| `websearch` | "Search for AI news" | Bing web search |

### Math Engine Capabilities

```mermaid
mindmap
  root((Math Engine))
    Basic Operations
      Addition
      Subtraction
      Multiplication
      Division
    Advanced Functions
      Power
      Square Root
      Cube Root
    Trigonometry
      sin
      cos
      tan
    Logarithms
      log
      ln
      log10
    Constants
      pi
      e
    Other
      abs
      modulo
      factorial
```

### System Information Tools

| Category | Information Provided |
|----------|---------------------|
| **CPU** | Processor name, cores, speed |
| **RAM** | Total, available, usage % |
| **GPU** | Graphics card name, VRAM |
| **OS** | Windows version, build |
| **Storage** | Drive sizes, free space |

---

## Smart Router Configuration

### Tool Requirements

| Tool | Settings Required | External Access |
|------|-------------------|-----------------|
| **General** (time, date, random) | None | None |
| **Math** | None | None |
| **System Info** | None | None |
| **Weather** | API Key | Internet |
| **Web Search** | API Key | Internet |
| **AI Response** | Model loaded | Depends |

### Settings Matrix

| Category | Setting | Default | Options |
|----------|---------|---------|---------|
| **General** | Enable Tools | On | On/Off |
| **Advanced** | Enable Tools | On | On/Off |
| **Privacy** | Terminal Access | Off | On/Off |
| **Privacy** | Screen Access | Off | On/Off |

---

## Installation

> For detailed step-by-step instructions, see the sections below.

### Option 1: Portable Package (Recommended)

1. Download from [OneDrive](https://1drv.ms/u/s!AolBzplxAIDOGegYAfHlWV4mDgII52?e=rCw3yF)
2. Extract to any folder
3. Download the AI model (see below)
4. Run `ChiefPilot.exe`

### Option 2: Build from Source

```powershell
# Clone the repository
git clone https://github.com/amzmihon/ChiefPilot.git
cd ChiefPilot

# Restore dependencies
dotnet restore

# Build the application
dotnet build --configuration Release

# Run the application
dotnet run --project ChiefPilot
```

### Download the AI Model

The BitNet b1.58 2B4T model is required for local AI inference.

1. Download from [Hugging Face](https://huggingface.co/microsoft/bitnet-b1.58-2B4T-GGUF)
2. Place `bitnet-b1.58-2B4T.gguf` in the `Engine/BitNet/models/` folder
3. Ensure `llama-server.exe` is in `Engine/BitNet/`

### Model Folder Structure

```
ChiefPilot/
    Engine/
        BitNet/
            llama-server.exe
            models/
                bitnet-b1.58-2B4T.gguf
    ChiefPilot.exe
    ...
```

---

## Project Architecture

### Solution Structure

```mermaid
graph TB
    subgraph ChiefPilot["ChiefPilot Solution"]
        A[App.xaml] --> B[MainWindow.xaml]
        B --> C[NavigationView]
        C --> D[ChatPage]
        C --> E[HistoryPage]
        C --> F[SettingsPage]
    end
    
    subgraph ViewModels["ViewModels"]
        G[ChatViewModel]
        H[SettingsViewModel]
    end
    
    subgraph Services["Services"]
        I[LlamaService]
        J[SpeechService]
        K[ToolRouterService]
        L[ExternalLLMService]
    end
    
    D --> G
    F --> H
    G --> I
    G --> J
    G --> K
    G --> L
```

### Key Components

| Component | Description |
|-----------|-------------|
| **App.xaml(.cs)** | Application entry point and global resources |
| **MainWindow.xaml** | Main window with navigation |
| **ChatPage.xaml** | Chat interface with message display |
| **SettingsPage.xaml** | All configuration options |
| **ChatViewModel** | Observable collection for real-time chat updates |
| **LlamaService** | BitNet server management and API |
| **ToolRouterService** | Smart query routing and tool execution |

### Data Flow

```mermaid
sequenceDiagram
    participant U as User
    participant V as ViewModel
    participant R as Router
    participant T as Tools
    participant L as LLM
    
    U->>V: Enter message
    V->>R: Route query
    R->>R: Detect intent
    alt Tool detected
        R->>T: Execute tool
        T-->>R: Tool result
    else AI query
        R->>L: Forward to LLM
        L-->>R: AI response
    end
    R-->>V: Response
    V-->>U: Display message
```

---

## Configuration

### Settings Location

```
%LOCALAPPDATA%\ChiefPilot\settings.json
```

### Key Settings

| Setting | Default | Description |
|---------|---------|-------------|
| `Theme` | System | Dark, Light, or System |
| `Temperature` | 0.7 | AI response randomness |
| `MaxTokens` | 2048 | Maximum response length |
| `Threads` | Auto | CPU threads for inference |
| `ContextSize` | 4096 | Token context window |

### Model Configuration

```json
{
  "ModelPath": "Engine/BitNet/models/bitnet-b1.58-2B4T.gguf",
  "ServerPath": "Engine/BitNet/llama-server.exe",
  "Port": 8080,
  "Threads": 8,
  "ContextSize": 4096
}
```

---

## Troubleshooting

### AI Server Not Starting

1. **Check model file** - Ensure `bitnet-b1.58-2B4T.gguf` is in the correct location
2. **Check server executable** - Verify `llama-server.exe` exists in `Engine/BitNet/`
3. **Port conflict** - Check if port 8080 is already in use
4. **Antivirus** - Some AV software may block the server

### Slow Response Times

1. **Increase threads** - Go to Settings then Performance then Thread Count
2. **Reduce context size** - Lower context window saves memory
3. **Close other apps** - Free up CPU resources
4. **Check temperature** - Ensure CPU isn't thermal throttling

### External LLM Not Working

1. **Check API Key** - Make sure your API key is correct
2. **Verify endpoint** - Confirm the API endpoint URL
3. **Test connection** - Use the "Test Connection" button in settings
4. **Check internet** - Ensure you have network connectivity

### Application Won't Start

1. **VC++ Runtime** - Install [Visual C++ Redistributable](https://aka.ms/vs/17/release/vc_redist.x64.exe)
2. **.NET Runtime** - The portable version includes this, but check if corrupted
3. **Run as Admin** - Try running with administrator privileges
4. **Check logs** - Look in `%LOCALAPPDATA%\ChiefPilot\logs\`

---

## Credits

### Core Technologies

- [**Microsoft BitNet**](https://huggingface.co/microsoft/bitnet-b1.58-2B4T-GGUF) - Revolutionary 1-bit quantization
- [**llama.cpp**](https://github.com/ggerganov/llama.cpp) - High-performance inference engine
- [**WinUI 3**](https://github.com/microsoft/microsoft-ui-xaml) - Modern Windows UI framework
- [**.NET 9**](https://dotnet.microsoft.com/) - Cross-platform development framework

### Open Source Community

Special thanks to all contributors and open-source projects that made ChiefPilot possible.

### Development

This project was **Vibe Coded** with [GitHub Copilot](https://github.com/features/copilot), demonstrating the power of AI-assisted software development.

---

## License

This project is licensed under the **MIT License** - see the [LICENSE](LICENSE) file for details.

---

<p align="center">
  <img src="Assets/chiefpilot-banner.png" alt="ChiefPilot" width="400"/>
  <br>
  <sub>Made with love for the Windows AI community</sub>
  <br>
  <sub>Powered by Microsoft BitNet b1.58 2B4T | Vibe Coded with GitHub Copilot</sub>
</p>
