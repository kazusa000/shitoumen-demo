# 命运石之门 3D · 首次 D-Mail (`shitoumen-demo`)

<p align="center">
  <img src="docs/cover.jpg" alt="命运石之门 3D 封面" width="760" />
</p>

一款基于 **Unity 6.7 LTS (URP) + UniVRM + lilToon** 构建的非商用同人 3D 电影化视觉小说 / 互动演出 Demo，完整呈现未来道具研究所（Lab）从盛夏午后到深夜实验的经典桥段：**「凝胶香蕉、LabMem 004 与首次 D-Mail」**（α 世界线 `0.571024%` → `0.571015%`）。

> **直接试玩**：无需安装 Unity，前往本仓库 [**Releases 页面**](https://github.com/kazusa000/shitoumen-demo/releases) 下载最新 Windows 64 位独立可执行压缩包，解压后双击 `SteinsGate3D.exe` 即可开玩。

---

## 主要特性

- **电影化三渲二演出**：基于 Unity URP + `lilToon` 定制二次元光照与描边、Cinemachine 镜头切换、昼夜氛围光影（盛夏 / 黄昏 / 深夜 / 变动后）与原生 **4K 无边框全屏**渲染。
- **全剧 68 句纯手动 K 帧演出（`v1.0` 重制亮点）**：包含冈部伦太郎、牧濑红莉栖、椎名真由理（及客串资产桥田至）VRM 1.0 模型，全部 68 句共 **204 条三人同拍手 K 角色轨 + 68 条定制运镜轨**，经 VRM 绑定姿校准的 `FK01` 无损骨骼/眉眼/眼球格式导出进 Unity（抽测最大关节偏差 `< 0.03 mm`），叠加实时口型与发衣物理。
- **可交互未来道具研究所**：支持第一人称自由漫游与重点调查（电话微波炉、凝胶香蕉特写、IBN/绿屏电脑）、3D 翻盖手机 `Phone Trigger` 抉择与双结局（发送 D-Mail 触发 Reading Steiner / 暂缓发送）。
- **中文界面字幕 + 日语情感配音 + 自定义 BGM**：开箱即享完整中文界面/字幕与日语配音，并支持在运行目录 `CustomBGM/` 放入本地 WAV 实时热替换各幕背景音乐。

---

## 快速试玩（Windows 64 位）

1. 从 [Releases](https://github.com/kazusa000/shitoumen-demo/releases) 下载最新 `SteinsGate3D_CanonDemo_v1.0_win64.zip` 并**完整解压**。
2. 保留整个文件夹结构，双击 `SteinsGate3D.exe` 启动（默认原生分辨率无边框全屏，按 `Alt + Enter` 可切换窗口/全屏）。

### 基础操作

| 场景 | 按键 / 操作 | 说明 |
| :--- | :--- | :--- |
| **标题页 / 菜单** | 鼠标点击 或 `↑` / `↓` + `Enter` | 选择「开始实验」进入剧情 |
| **系统菜单** | `Esc` | 暂停、存读档、返回标题或退出 |
| **实验室调查** | `WASD` + 鼠标环视，`E` 调查，`Enter` 直达下一目标 | 依次调查电话微波炉、茶几上的香蕉、微波炉左侧电脑 |
| **剧情推进** | `Space` / 鼠标左键、`A` 自动播放、按住 `Ctrl` 快进 | 自由控制阅读节奏 |
| **记录与道具** | `B` 回看对话记录（滚轮/上下键翻页）、`G` 查看探测仪 | 漫游时可在茶几前按 `E` 翻看凝胶样品 |
| **3D 翻盖手机** | `P` 开合手机；点击手机屏或按 `1` 发送 / `2` 暂缓 | 决定是否向过去发送 LOTO6 D-Mail |
| **快速存档** | `F5` 保存 / `F9` 读取 | 存档保存在游戏目录 `UserSettings/canon-slot.json` |

---

## 本地打开 Unity 工程

### 环境要求
- **Unity 编辑器**：`6000.7.0f1`（Unity 6.7 LTS，带 Windows 构建支持）
- **核心依赖**（已配置于 `UnityProject/Packages/manifest.json`，由 OpenUPM 自动拉取）：
  - `com.unity.render-pipelines.universal` `17.7.0`
  - `com.unity.cinemachine` `6.7.0`
  - `com.unity.inputsystem` `6.7.0`
  - `com.vrmc.vrm` `0.131.5`（UniVRM）
  - `jp.lilxyzw.liltoon` `2.4.1`（lilToon）

### 打开步骤
1. 克隆本仓库：
   ```bash
   git clone https://github.com/kazusa000/shitoumen-demo.git
   ```
2. 使用 Unity Hub 打开 `UnityProject/` 目录（首次打开会自动导入资源并恢复 OpenUPM 包）。
3. 主可玩场景位于 `UnityProject/Assets/Scenes/Lab_Playable.unity`，可直接进入 Play Mode 运行，或使用 `Assets/Game/Editor/Release.cs` 构建 Windows x64 独立发行包。

---

## 目录结构

```text
shitoumen-demo/
├── UnityProject/
│   ├── Assets/
│   │   ├── Environment/Lab/     # 未来道具研究所场景与光照/构建脚本
│   │   ├── Game/                # 剧情演出、动捕状态机、手机抉择、UI、混音与打包脚本
│   │   ├── PlanA/               # 牧濑红莉栖 VRM 与渲染配置
│   │   ├── PlanA_Okabe/         # 冈部伦太郎 VRM 与渲染配置
│   │   ├── PlanA_Mayuri/        # 椎名真由理 VRM 与渲染配置
│   │   ├── PlanA_Daru/          # 桥田至 VRM 与渲染配置
│   │   ├── Scenes/              # Lab_Playable.unity 等场景
│   │   └── Settings/            # URP 渲染管线资产
│   ├── Packages/                # Unity 包清单与 OpenUPM 配置
│   └── ProjectSettings/         # Unity 项目设置
├── performance/                 # v1.0 全剧 68 句 Blender 纯手 K 演出源码、规范与 FK01 导出工具
├── docs/                        # 电影化分镜剧本、管线文档与封面图
└── OpenUnity.ps1                # Windows 快速启动脚本参考
```

---

## 致谢人员名单 / Credits

- **总设计师**：Toumakazusa / Gemini 4 Neon
- **手 K 动画制作与总工程师**：GPT 6.3 Astra
- **模型制作**：Tripo 智能网格 P2 / GPT 6.3 Astra
- **配音**：GPT-SoVITS
- **视频转骨骼动画（早期原型探索）**：FlowHMR
- **视频生成**：MiniMax H3
- **参考图片生成**：GPT Image 2.5
- **算力提供**：Google Colab

---

## 免责声明 / Disclaimer

本项目为**非商用粉丝同人及 AI 辅助 3D 游戏开发流程技术实验项目**，仅供学习、研究与交流使用，**严禁用于任何商业用途**。  
《命运石之门（Steins;Gate）》原作角色、剧情、设定、音乐及相关知识产权均归 **MAGES. / 5pb. / Nitroplus** 等原版权方所有。如涉及版权问题请联系仓库维护者处理。
