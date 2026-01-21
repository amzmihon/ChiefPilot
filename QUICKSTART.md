# ?? ChiefPilot Quick Start Guide

Welcome! This guide will get you up and running with ChiefPilot in **under 5 minutes**.

---

## ?? Prerequisites

- **Windows 10** (version 1809 or later) or **Windows 11**
- **x64 processor** (Intel or AMD)
- **8 GB RAM** minimum (16 GB recommended)
- **2 GB free disk space** (for the model file)

---

## ? Quick Start (3 Steps)

### Step 1: Download ChiefPilot

**Option A: Download Release (Recommended)**
1. Go to [Releases](https://github.com/amzmihon/ChiefPilot/releases)
2. Download `ChiefPilot-v1.0.0-win-x64-portable.zip`
3. Extract to any folder (e.g., `C:\ChiefPilot\`)

**Option B: Clone Repository**
```bash
git clone https://github.com/amzmihon/ChiefPilot.git
cd ChiefPilot
```

---

### Step 2: Download the AI Model ??

The BitNet b1.58 2B4T model is **required** but not included due to its size (~1.1 GB).

#### Download from Hugging Face:

?? **[Download ggml-model-i2_s.gguf](https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/blob/main/ggml-model-i2_s.gguf)**

**Direct download link:**
```
https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/resolve/main/ggml-model-i2_s.gguf
```

#### Alternative: Using Command Line

```powershell
# Using curl (Windows 10/11)
curl -L -o ggml-model-i2_s.gguf "https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/resolve/main/ggml-model-i2_s.gguf"

# Using wget
wget "https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/resolve/main/ggml-model-i2_s.gguf"
```

#### Alternative: Using Hugging Face CLI

```bash
# Install huggingface-cli
pip install huggingface_hub

# Download the model
huggingface-cli download microsoft/bitnet-b1.58-2B-4T-gguf ggml-model-i2_s.gguf --local-dir .
```

---

### Step 3: Place the Model File ??

After downloading, place the model file in the correct location:

#### For Portable/Release Build:

```
ChiefPilot-Portable/
??? ChiefPilot.exe
??? Engine/
?   ??? llama-server.exe
?   ??? ggml.dll
?   ??? llama.dll
?   ??? BitNet/
?       ??? models/
?           ??? bitnet-b1.58-2B-4T-gguf/
?               ??? ggml-model-i2_s.gguf  ? PUT THE FILE HERE!
```

#### For Development (Source Code):

```
ChiefPilot/
??? Engine/
?   ??? llama-server.exe
?   ??? ggml.dll
?   ??? llama.dll
?   ??? BitNet/
?       ??? models/
?           ??? bitnet-b1.58-2B-4T-gguf/
?               ??? ggml-model-i2_s.gguf  ? PUT THE FILE HERE!
??? ChiefPilot.csproj
??? ...
```

#### Quick PowerShell Commands:

```powershell
# For Portable build - create folder and move model
mkdir -Force "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf"
move ggml-model-i2_s.gguf "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf\"

# Verify the file is in place
dir "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf\*.gguf"
```

---

## ?? Run ChiefPilot

### Option A: Run Portable Build
Simply double-click `ChiefPilot.exe`

### Option B: Run from Source
```bash
dotnet run
```

### Option C: Build and Run
```bash
# Build
dotnet build -c Debug -p:Platform=x64

# Run
.\bin\x64\Debug\net9.0-windows10.0.22621.0\win-x64\ChiefPilot.exe
```

---

## ? Verify It's Working

When ChiefPilot starts successfully, you should see:

1. **Window appears** with modern Windows 11 Mica backdrop
2. **Status indicator** shows "Connected" (green dot in top-right)
3. **Welcome message** displays your CPU model
4. **Chat input** is enabled and ready

If you see "Disconnected" (red dot):
- Check that the model file is in the correct location
- Check that `Engine/llama-server.exe` exists
- Try running as Administrator

---

## ?? Complete Folder Structure

```
ChiefPilot/
??? ?? ChiefPilot.exe              # Main application
??? ?? ChiefPilot.dll              # Application library
??? ?? ChiefPilot.deps.json        # Dependencies
??? ?? ChiefPilot.runtimeconfig.json
?
??? ?? Engine/                      # AI Engine folder
?   ??? ?? llama-server.exe        # BitNet inference server
?   ??? ?? llama.dll               # Llama.cpp library
?   ??? ?? ggml.dll                # GGML tensor library
?   ?
?   ??? ?? BitNet/
?       ??? ?? models/
?           ??? ?? bitnet-b1.58-2B-4T-gguf/
?               ??? ?? ggml-model-i2_s.gguf  # ? THE AI MODEL (1.1 GB)
?
??? ?? Assets/                      # App icons and images
?
??? [.NET Runtime DLLs...]          # Self-contained runtime
```

---

## ?? Troubleshooting

### "Disconnected" Status

**Problem:** The app shows "Disconnected" and you can't chat.

**Solutions:**
1. **Check model file location:**
   ```powershell
   # This should show the 1.1 GB file
   dir "Engine\BitNet\models\bitnet-b1.58-2B-4T-gguf\*.gguf"
   ```

2. **Check if llama-server is running:**
   ```powershell
   Get-Process -Name "llama-server" -ErrorAction SilentlyContinue
   ```

3. **Try starting llama-server manually:**
   ```powershell
   cd Engine
   .\llama-server.exe --model "BitNet\models\bitnet-b1.58-2B-4T-gguf\ggml-model-i2_s.gguf" --port 9999 --host 127.0.0.1
   ```

4. **Check port 9999 availability:**
   ```powershell
   netstat -an | findstr "9999"
   ```

### App Won't Start

**Problem:** Double-clicking ChiefPilot.exe does nothing.

**Solutions:**
1. Run as Administrator
2. Check Windows Event Viewer for errors
3. Ensure you're on Windows 10 (1809+) or Windows 11
4. Try the Debug build instead of Release

### Model Download Issues

**Problem:** Download is slow or fails.

**Solutions:**
1. Use a download manager
2. Try the Hugging Face CLI method
3. Use a VPN if Hugging Face is blocked in your region
4. Try the mirror: `https://hf-mirror.com/microsoft/bitnet-b1.58-2B-4T-gguf`

---

## ?? You're Ready!

Once you see the green "Connected" status, you can:

- ?? **Chat** with the AI by typing messages
- ?? **Customize** settings (temperature, sampling, etc.)
- ?? **Enable voice** input/output in Settings
- ?? **Upload files** for context (enable in Settings)

### Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Enter` | Send message |
| `Ctrl+Enter` | Send message |
| `Shift+Enter` | New line |

---

## ?? Next Steps

- Read the full [README.md](README.md) for all features
- Check [CONTRIBUTING.md](CONTRIBUTING.md) to contribute
- Explore Settings for advanced AI parameters
- Join discussions on [GitHub Issues](https://github.com/amzmihon/ChiefPilot/issues)

---

## ?? Important Links

| Resource | URL |
|----------|-----|
| **BitNet Model** | [Hugging Face](https://huggingface.co/microsoft/bitnet-b1.58-2B-4T-gguf/blob/main/ggml-model-i2_s.gguf) |
| **Microsoft BitNet** | [GitHub](https://github.com/microsoft/BitNet) |
| **ChiefPilot Releases** | [GitHub Releases](https://github.com/amzmihon/ChiefPilot/releases) |
| **Report Issues** | [GitHub Issues](https://github.com/amzmihon/ChiefPilot/issues) |

---

<p align="center">
  <strong>Built with ?? by amzmihon</strong>
  <br>
  <sub>Vibe Coded with GitHub Copilot | Powered by Microsoft BitNet b1.58 2B4T</sub>
</p>
