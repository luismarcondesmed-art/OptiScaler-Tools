---
name: optiscaler-rr-fork
description: >-
  Arquitetura, compilação C++/HLSL, empacotamento e integração no OptiScaler Tools do port de
  AMD FSR Ray Regeneration (FSR-RR) para OptiScaler 10 (cp2077_rrfork e pacotes Path Tracing).
  Use ao trabalhar em Ray Reconstruction/Regeneration, shaders FSRD, MFG com DLSS Enabler,
  pacotes path-tracing ou controles [FSR-RR] e logs de diagnóstico.
---

# Port FSR Ray Regeneration (FSR-RR) e Pacotes Path Tracing

O workspace contém o port nativo C++/HLSL que traduz solicitações **NVIDIA DLSS Ray Reconstruction** (`ngx_feature=13` via Streamline) para o denoiser **AMD FSR Ray Regeneration 1.1** (FidelityFX SDK 2.2.0) integrado ao **OptiScaler 10**, voltado inicialmente para `Cyberpunk2077.exe` em DirectX 12.

## 1. Diretórios no Workspace

- `cp2077_rrfork/`:
  - `port/`: Código-fonte C++ e shaders HLSL adaptados sobre a nightly `10.0.0-dev` (`380b9c67594474778ef269d9ce9120461412977c`).
  - `output/nightly-20261105-*-cp2077-*`: Pacotes datados prontos para instalação (sendo `nightly-20261105-172559-cp2077-emissive` a revisão mais recente).
  - `README.md`, `ANALISE-RR.md`, `ANALISE-MFG.md` & `VALIDACAO.md`: Documentação do pipeline, negociação MFG, revisões de shaders (bordas de grupo 8, far-plane reverse-Z, painéis emissivos, cintilação de sombras) e resultados em GPU Radeon RX 9060 XT.
- `OptiScaler-FSR-RR-fsr-rr-cp2077/`: Repositório de referência do fork upstream de Olivier Pelgrin / Zach Hembree / LordRhysJones (`FORK-NOTICE.md`, licença **GPL-3.0** — preservar autoria e avisos de licença).
- `src/PreparedPackages.cs` & `src/RayRegenerationInterface.cs`: Integração do canal Path Tracing e controles `[FSR-RR]` dentro do `OptiScaler-Tools.exe`.

## 2. Contrato de Descoberta de Pacotes Path Tracing (`PreparedPackages.cs`)

O `OptiScaler-Tools.exe` descobre pacotes Path Tracing automaticamente nas pastas:
1. `cp2077_rrfork/output/<pacote>`
2. `output/path-tracing/<pacote>`

Requisitos para um pacote aparecer no seletor **OptiScaler package** (`Add a game → Advanced options` e `Games → Update`):
- Conter `OptiScaler.dll`, `OptiScaler.ini` (e dependências completas próprias do pacote) + `instalacao.json`.
- Em `instalacao.json`, declarar:
  ```json
  {
    "optiscaler": "nightly-20261105-172559-cp2077-emissive",
    "versionSha256": "<sha256-da-dll>",
    "linkedUtc": "2026-11-05T20:25:59Z",
    "pathTracingExecutables": ["Cyberpunk2077.exe"]
  }
  ```
- O pacote só é listado quando o executável alvo coincide (case-insensitive) com `pathTracingExecutables`.
- A escolha fica gravada em `OptiScaler-Tools.install.json` (`pathTracing: true`, `optiscaler: "<id>"`) e o update segue no canal Path Tracing: usa o pacote mais novo (`linkedUtc`) do mesmo executável, sempre com a opção de retornar à nightly oficial.

## 3. Controles `[FSR-RR]`, Diagnóstico e MFG no Editor

- **Seção `[FSR-RR]` no `OptiScaler.ini`**:
  - `Enabled=true|false`: Ativa/desativa o redirecionamento DLSS-RR → FSR Ray Regeneration 1.1 (requer DX12 e suporte FP8 na GPU AMD).
  - `Diagnostics=true|false` (**Record detailed RR diagnostics** em `INI editor → Quick controls`): Gera log dedicado com rotação de 512 KiB em:
    `<pasta-do-executavel>\OptiScaler\log\OptiScaler-FSR-RR.log`
  - Eventos chave no log dedicado: `CAPABILITY`, `REQUEST` (`ngx_feature=13 backend=FSR Ray Regeneration`), `COVERAGE`, `CALIBRATION`, `BUFFER`, `CAMERA`, `DENOISE`, `COMPOSE`, `EVAL`, `MFG_PROVIDER`, `MFG_OPTIONS`, `MFG_EVAL` e `MFG_PRESENT`.
  - O botão **Open RR log** em `src/RayRegenerationInterface.cs` resolve esse caminho a partir da instalação selecionada no editor.
- **Multi-Frame Generation (MFG) com RR ativo**:
  - Com `FGInput=nvngxfg`, o Streamline controla a apresentação e o `dlss-enabler-headless.dll` (`FGNvngxReplacement=Arturs` ou seleção automática a partir de `Combo` quando RR está ligado) gera os quadros; `[DLSSG] OverrideInterpolationCount` controla `x2` (`1`), `x3` (`2`), `x4` (`3`) ou `x5` (`4`).

## 4. Compilação Nativa do Port (`cp2077_rrfork/port`)

Em ambiente com Visual Studio 2022 Build Tools (`v143`, ou `-p:PlatformToolset=v145` no VS 2026) e Windows SDK com `dxc.exe`:

```powershell
msbuild cp2077_rrfork/port/OptiScaler.sln /m /p:Configuration=Release /p:Platform=x64
```

- **Atenção aos shaders HLSL**: Os quatro shaders de pré-processamento/composição FSRD usam **Shader Model 6.6 com tipos de 16 bits** (`/enable-16bit-types`) via etapa `FxCompile` do projeto. **Nunca** use `shader_tools/build_precompiled_shader.bat` (que compila para `cs_6_0` sem 16-bit types e corrompe os blobs). Se editar um `.hlsl` e o MSBuild não recompilar o `.h`/`.cso`, atualize o timestamp do `.hlsl` antes do build.
- Ao validar mudanças no port ou na integração WPF, nunca modifique uma instalação real do Cyberpunk 2077 sem solicitação explícita do usuário; use sempre pastas sintéticas de teste.
