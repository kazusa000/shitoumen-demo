# 黄昏 17–36 离线交接

在项目根目录执行以下命令。重建仅需角色源工程、游戏资源、共享导出脚本及本目录源码。最后两项为可选检查。构图检查按 `framing.py` 中的帧表生成一张六列的 `proof.png`，仅显示模型和对白遮挡区，未渲染实验室道具、贴图、游戏补光及物理。

```powershell
& '<path-to-blender>/blender.exe' -b --factory-startup --threads 3 --python-exit-code 1 -P performance/dusk/stage.py
python -B performance/takes.py check (17..36)
python -B performance/dusk/review.py
& '<path-to-blender>/blender.exe' -b --factory-startup --threads 3 --python-exit-code 1 -P performance/dusk/framing.py
```

每人一份手 K 表，表内七行依次控制重心和胸肩、头、眼球、右手、左手、表情、眨眼。姿势与指形在 `chart.py`，镜头在 `lens.py`。连句沿用末姿。编辑前句后重建该角色全幕即可，命令末尾可加 `-- Okabe`、`-- Kurisu`、`-- Mayuri` 或 `-- camera`。共 5021 帧，含每句尾部收势，实播对白 153.39 秒。每句三份 bytes、三份 marks 和一份 camera.json。

## 中央实机复验

- 17 末尾沿用 Direct 的沙发换位。18 的手 K 摄像机只用角色机位，原 8 号机位换位条件不会成立。第 34–52 帧切冈部，其间第 36 → 37 帧用髋部轨匹配剧本指定的炉前站位，随后拍炉口。请检查裙摆、手中香蕉、门轴和 18 → 19 的混合。如中央修改 Direct 使其无条件换位，需同步移除这段补偿。
- 19、29 的手机浮层预留在右侧，28 末段使用右手握机姿势。30 表演伸手索看，没有新增手机挂点。20、21 依赖原双人站位。22、23 以门轴插镜表现开门与空炉，未改变角色站位。
- 27 使用 Sofa 的固有偏移。取样和送到唇边以右食指末节延长 16 毫米计算，送入口部停顿保留原剪辑。导出日志中的残差是到设计目标点的距离。实际球体还有 Experiment.cs 的 9 毫米前移与实时唇形，请在有物理和口型时复验。
- 32 的编号切到听者，34 的两次亮眼手势接红莉栖的反应，36 用三人全景交给夜幕。复验侧重跳句、回看、36 → 37 站位和对白窗遮挡。
