# v1.0 手 K 演出接入规范

v1.0 已接入全部 68 句，每句有三人各一条完整的身体、眼球、表情轨和一条运镜轨。阶段 0 样本是盛夏 02 → 03 → 04。03 依据提供的 Kurisu_After_Hours.blend 重排表演节拍，02、04 两位主讲人的手工姿势表及听者反应见 summer/stage0.py。脚本在内存中创建 Blender Action，按需重建，避免另存含贴图和模型的大工程。

## v1.0 中央复验

1. 在项目根目录执行 `python -B performance/takes.py check all`。Unity 关闭后运行 `python -B performance/takes.py publish all`。第 49 句保留开头的呼喊，共 5.91 秒，198 帧，动作和镜头的时间映射见 endings/endings.py。
2. 运行 `powershell -NoProfile -ExecutionPolicy Bypass -File PreviewHand.ps1 -Review -Draft`。验收使用 Unity Play Mode，检查 68 句的轨道、实时口型和关节偏差，重点镜头输出至 verification/v1_review。第 27 句按 30 fps 取样，其他句按 10 fps 取样。非重点句只测开头。
3. 构建入口为 Unity 的 `-batchmode -quit -executeMethod M3.Release.Build`，使用项目内已发布资源，检查三人轨、镜头、字体与 68 句语音。打包时从 mix.json 指向的原始目录复制 6 首乐曲与 38 条音效。
4. 独立包快速复验用 `SteinsGate3D.exe -batchmode -force-d3d11 -m3-smoke -hand-check`。测试存档为包内 UserSettings/canon-smoke.json，正常游戏使用独立的 canon-slot.json。

## 四路目录与责任

| 目录 | 范围 | 句数 | 交接 |
| --- | --- | ---: | --- |
| performance/summer | 01–16 | 16 | 10 后进入调查，11–12、13–14、15–16 的顺序可变 |
| performance/dusk | 17–36 | 20 | 从调查进入 17，36 接 37 |
| performance/night | 37–46 | 10 | 46 留出手机选择的静止姿势 |
| performance/endings | 47–64、47B–50B | 22 | 两线都从 46 出发，49 有世界线演出 |

每路只写自己的目录。各目录的 plan.json 给出逐句说话人、台词、实播秒数、末帧及音频剪辑点。不得改共享脚本、其他幕、原始 .blend、VRM、语音、音乐和 UnityProject。离线工位只读资源，不开 Unity。中央集成者统一检查并发布。每路保留手 K 源码或仅含 Action 的 Blender 库，以及下列离线输出。

```text
performance/<幕>/out/<原始句号>/
  Okabe.bytes   Kurisu.bytes   Mayuri.bytes
  Okabe.marks   Kurisu.marks   Mayuri.marks
  camera.json
```

ID 保留两位数字和原始 B 后缀。marks 是 Blender 的相对髋部测量值，仅用于验收。camera.json 可省略，此时原导演的镜头、插入和特写生效。多角色镜头仍应交付三轨。使用原导演的物件插入、座位切换、走位时，参照 UnityProject/Assets/Game/Direction.cs 中的 Cast 和 Direct。手机、微波炉、沙发、香蕉、两人接触等须针对实机接触点单独验收。

## 时间与关键帧

- 每秒 30 帧，起帧 1。实播第 t 秒对应 1 + 30t。末帧为 ceil((seconds + 0.65) × 30) + 1。尾部手 K 收势，留给自动切句。手动等待读到末帧时保留最终姿势。回看、手机、暂停冻结剧情时钟。
- 听音源取 UnityProject/Assets/Game/Resources/Canon/Voice/<ID>.wav。plan.json 的 edits 依次是原音中切去的起秒、止秒和插入的静音秒数。与 DialogueEdit.cs 对应，原音文件不改。script.json 的 seconds 是缺少语音时的回退值。例 02 的 7.44 秒经三处剪辑后是 6.18 秒。
- 手工为每句安排预备、重音、停顿、听者反应、余势和交接。起始 0.20 秒混合上一句真实姿势，避免把主重音压在前六帧。连续镜头的末姿与次句初姿应匹配。退回旧动作的混合为 0.22 秒。
- 使用 assets/<英文小写角色>/output/<角色>.blend 原骨架，单位米，朝向 Blender −Y，向上 +Z。只动画骨骼旋转和 hips 位移。禁止缩放、改骨长、移动 Armature 对象或用其他骨骼平移伪造接触。IK 可辅助摆姿势，最终以原骨架求值。pose.py 沿用提供的 astra.py 中的姿势表插值、双段肢体、肩和指节控制。腕部在肩线中心的胸腔坐标中以毫米记录，依次为帧、位置、手指方向、手背法线、肘极向量、前臂分担的扭转比例。
- 眼球与头颈手 K。Performance 的形态键用 takes.FACE 中对应角色的名称，必须包含 Blink，单眼可用 BlinkLeft / BlinkRight。只导出实际打过键的通道。手 K 负责眉眼及静音时嘴角，发音期间自动让出唇部；Aa、Ih、Uu、Ee、Oh 交给 uLipSync。头发、领带、裙摆和衣摆由 UniVRM SpringBone 解算。上镜前检查眨眼、眼线、手指、衣物穿插、急停及切句。
- 摄像机每键为 (帧, 角色序号, 世界机位 xyz, 世界目标 xyz, 垂直视角度数)。序号 0/1/2 分别指冈部、红莉栖、真由理。角色序号变化时硬切，相同则平滑插值。角色序号也选择游戏的肖像补光。首键为 1，帧号递增。对话窗遮住画面下方约四分之一，手势要避开。实验室初始站位和比例见 Editor/Assemble.cs。使用绝对世界坐标，离线预览时把 Blender 向量 (x,y,z) 转成 (−x,z,−y)，再乘站位旋转和缩放。

## 导出与合入

源脚本入口示例见 summer/stage0.py。使用自有手 K Action 时先加载对应的原骨架及 Action，并确保形态键在 Performance 上求值，再调用以下接口。默认时钟逐帧读取，若复用提供的手 K 参考，可传入显式关键帧时间映射作为第四参数。

```python
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import takes as t
# 在 Blender 已打开对应角色动作的前提下
t.export('03','Kurisu',['Blink','KFocusBrow','KFury','KPress'])
# 三人逐一导出后，再按需要写一条摄像机轨
t.camera('03',[(1,1,.08,1.56,.44,1,1.49,1.21,25),
               (178,1,.02,1.56,.61,1.04,1.506,1.2,24)])
```

在项目根目录执行，离线制作人只运行前两行。第三行起由中央集成者在 Unity 关闭后执行。全量检测用 python performance/takes.py check all。只有时长表需重算时才由中央运行 python performance/takes.py plan。

```powershell
& '<path-to-blender>/blender.exe' -b --factory-startup --python-exit-code 1 -P performance/summer/stage0.py
python performance/takes.py check 02 03 04
python performance/takes.py publish 02 03 04
powershell -NoProfile -ExecutionPolicy Bypass -File PreviewHand.ps1
```

发布先校验三轨的帧长、骨名、表情白名单、四元数、有限值及镜头键，再写入 UnityProject/Assets/Game/Resources/Canon/Hand/<幕>/<ID>/。离线数据无共享索引。缺轨回退原演出，错误文件会报错。移除已经发布的摄像机轨需在中央显式处理旧文件和 meta。

## 运行时及复验

FK01 是小端 float32。文件头依次为四字节标识、int32 角色序号、帧率、帧数、表情通道数、float32 实播秒数，再接 54 个骨名和各表情名，均以零字节结束。每帧记录髋部位移 xyz、54 组 xyzw 单位四元数和按表头排序的表情权重。以游戏 .vrm 的实际 T 姿势作基准，先求 Blender 姿势相对 VRM 的旋转，再剥离父级的旋转。不可直接用 .blend 的静止姿势代替 VRM 绑定姿势。

Sequence 在 Begin 加载本句，MotionSlots 在 LateUpdate 430 写入完整骨架并跳过旧程序动作。Performer 在 500 混合唇形和表情，执行一次 VRM 物理，再写入独立眼球轨。摄像机键与对白同钟。原场景、底模和音轨保持原样。

PreviewHand.ps1 只跑阶段 0，添加 -Draft 以 960×540 试录。正式版在 Unity Editor Play Mode 的 Lab_Playable 场景以 1920×1080、30 fps 采集游戏镜头和 UI，AudioRenderer 采集游戏立体声，FFmpeg 编码。此为固定时间步录制，不能用来衡量实时帧率。输出在 verification/v1_stage0，play.log 记录口型、物理、四个关节相对髋部的最大位置误差及菜单、回看、跳句测试。校准排除最初的混合段。首次重建 Library 若早于材质转换着色器导入，预览入口会补导入三位主角的缺失 VRM 缓存。

## 阶段 0 验收口径

在 editor Play Mode 使用实际 Lab_Playable 场景，保留原对白框及游戏混音。录制完成后另测回看、开关手机、暂停与恢复、提前从 03 切至 04，以及从 04 通过 Begin(null) 释放至自由漫游。

验收程序从 .marks 读取 leftEye、rightHand、rightIndexDistal、leftFoot 相对髋部的位置，扣除 Unity 场景站位、旋转与角色整体比例，只在每句 0.21 秒后逐帧对比。任意最大偏差大于 0.5 毫米会中止验收。该数据仅验证骨骼传递，不能证明材质、布料、发丝或镜头与 Blender 离线渲染一致。镜头和灯光沿用游戏现场，手 K 肖像镜头应用运行时曝光补偿，冈部的嘴角保留部分笑意。输出画面和音轨以成片为准。
