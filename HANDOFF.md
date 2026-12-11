# HANDOFF — Doodle Spaceship

给接手的人和 agent 的交接文档。开工前先读完这一份。

## 1. 项目基本情况

- Unity 6000.3.6f1，2D，内置渲染管线。场景：`Menu`（build index 0）、`Main`（战斗，index 1）。`Menu 1.unity` 是旧场景，不在流程里。
- 主题：学生上课走神在纸上涂鸦。玩家**没有武器**，靠诱导敌方子弹误伤敌人，再用"墨线"作战：
  - 按住**左键**画线；墨线反弹子弹，反弹后的子弹直线飞行、不再追踪。
  - 画出闭合圈：清掉圈内敌方子弹，对圈内敌人造成伤害，并返还部分墨水。
  - 墨线消耗墨水，墨水随时间恢复；每笔有留存时间，到时淡出。
- 飞船实时跟随鼠标。**右键**释放当前技能（Bait 诱饵 / Shield 护盾 / Invensible 无敌）。（12 月 3 日起左右键互换，之前是右键画线、左键技能。）
- 一局 = 4 页纸，每页普通阶段 2:30，之后出 Boss；击杀掉铅笔屑，升级时三选一模组；老师会不定期巡视。
- 运行时 UI 统一用 Unity 自带字体 `LegacyRuntime.ttf`（`UIFont.Default`），中文靠系统字体回退。手写体 `MEllybO0_fONt` 不再用于 UI（T3）。
- **玩家可见文字走本地化表**（`Loc.Get("key")`，表在 `Core/LocTable.cs`），语言 zh-CN（默认）/ en，存在存档里，菜单右上角切换（T3）。
- 仓库：`main` 分支；git 历史从"基线"提交 `86cb794` 开始。

## 2. 已做的决定

| 决定 | 说明 |
| --- | --- |
| 玩家不射击 | 输出只来自敌方子弹误伤、反弹子弹、画圈和激光 |
| 墨线是核心 | 新机制优先考虑和墨线的互动 |
| 飞船升级项 | 原来的"速度/加速度"已改成"墨水上限/墨水恢复"（`ShipSaveData`） |
| 墨水属性入口 | 只能通过 `InkSystem.SetInkStats(max, regen, refill)` 设置，不用反射写私有字段 |
| 刷怪 | 波次 + 按时间解锁 + 权重 + 周期高峰 + 同屏上限（`Assets/Scripts/Spawn/`） |
| 敌人缩放 | 敌人和子弹都按 0.7 倍缩放（基线里统一缩小过） |
| 墨线层 | 墨线放在 Ignore Raycast 层（layer 2），避免触发 Cinemachine 碰撞震屏 |
| Dog 已还原 | 接入刷怪，冲刺能被墨线反射 |
| Boss 伤害模型（T1） | Boss 不继承 BasicEnemy，本体和部位都实现 `IBossTarget` 统一受伤；本体伤害 × 0.1（最少 1），部位正常伤害；被击败只看本体 |
| **中英双语，默认中文** | 玩家可见文字走 `Loc` 本地化表（中文、英文都要填）；日志、存档记录、调参面板仍用英文；代码注释用中文（T3） |
| 标准字体 | 运行时 UI 一律 `UIFont.Default`（LegacyRuntime.ttf），场景 / 预制体里的 Text 由 `UIFont` 运行时覆盖，不改 YAML（T3） |
| 技能不扣金币 | 技能释放只看冷却；技能的购买（解锁）价格不变 |
| **左键画线、右键技能** | 12 月 3 日互换。鼠标在可点击的 UI（按钮）上、暂停或选卡时按下左键不会落笔，要松开后再按 |
| 存档只走 SaveSystem | `data.xml` 只作为只读的默认模板，运行时不再写 XML |
| 新对象用代码创建 | 新系统大多用 `[RuntimeInitializeOnLoadMethod]` 在 `Main` 场景自动创建，尽量不改场景和预制体 |

## 3. 当前系统一览

### 设置 `Core/GameSettings.cs`、`Menu/SettingsPanel.cs`（T11）
- `GameSettings`：存档 `SaveData.settings`（`SettingsSave`：masterVolume、musicVolume、sfxVolume、shake、fullscreen（-1 = 没设置过））。主音量 = `AudioListener.volume`，音乐 / 音效音量由 `Sfx` 应用；**新加的震屏一律乘 `GameSettings.Shake(amp)`**（`InkCameraShake.Shake` 已经乘了，借用它的不用再乘）。
- `SettingsPanel`：代码生成的设置面板（独立 Canvas，sortingOrder 500）。主菜单按钮由 `MenuController` 生成，暂停菜单按钮由 `GameController.Start` 复制 Restart 生成。其他系统要加按钮：往 `SettingsPanel.ExtraButtons` 里加（标签 key + 回调，回调返回提示文字）。`SettingsPanel.IsOpen` 时 GameController 的 Esc 不切换暂停。

### 音效 `Audio/Sfx.cs`、`Audio/SfxSynth.cs`（T16）
- 第一次加载场景时自动创建 `[Audio]`（DontDestroyOnLoad）。**播放音效：`Sfx.Play(Sfx.Reflect, 位置)`**（名字常量在 `Sfx` 里）。每个音效的参数是 `SfxDef`（`Sfx.DefaultDefs()`）：合成参数 + 播放限流（`minInterval`、`maxVoices`、`pitchJitter`）。Play 模式下改 `[Audio]` 的参数会自动重新合成。
- 音乐只有一路程序生成的课堂环境底噪（`Sfx.ambience`）。音乐 / 音效音量在 `Sfx` 里乘 `GameSettings.MusicVolume` / `SfxVolume`，主音量是 `AudioListener.volume`。
- 接入方式：订阅事件（CombatEvents、`TeacherPatrol.OnPatrolWarning` / `OnCaught`、`PageDirector.PageTurnStarted`、`BossWeakPointCycle.PhaseChanged`）。T16 新增 `CombatEvents.OnEnemyLanded`（`EnemyDropIn.Land`）、`OnTeacherStrikeImpact`（`TeacherStrike.Impact`）、`BossWeakPointCycle.PhaseChanged`。画线声看 `InkSystem.IsDrawing`；按钮声由 `Sfx` 检测鼠标点到可交互 UI。
- `Esc` 暂停 → `AudioListener.pause`（底噪和按钮声的源 `ignoreListenerPause`，不停）。

### 打击反馈 `Run/HitFeedback.cs`、`Run/FeedbackSettings.cs`、`Run/FeedbackFx.cs`（T17）
- Main 场景自动创建 `[HitFeedback]`，参数在 `settings`（`FeedbackSettings.Current`），`enabled` 总开关。订阅 `CombatEvents.OnEnemyHit`（T17 新增，`BasicEnemy.Hurt` 发）、`OnBossHit`（T17 新增，`PageBoss.RaiseDamaged` 发）、`OnEnemyKilled`、`OnBulletReflected`、`OnLoopClosed`、`OnPlayerDamaged`。
- 特效是 `FeedbackFx`（SpriteRenderer / LineRenderer 两个模板，走 ObjectPool，按游戏时间播放）。贴图在 `DoodleArt.HitStar / InkCheck / PaperShard`。
- **顿帧**：击杀时把 `Time.timeScale` 临时设成 0.02，实时 0.03 秒后只在它还是 0.02 时恢复 1。**新写"保存 timeScale、稍后恢复"的代码请用 `HitFeedback.UnstoppedTimeScale()`**（RunManager 选卡、Intermission 课间已经改了），否则可能把 0.02 存下来、恢复后一直慢动作。

### 新手引导 `Pages/TutorialHints.cs`（T12）
- Main 场景自动创建 `[Tutorial]`。进度在存档 `SaveData.tutorial`（`basicStep`、`weakPointSeen`、`allySeen`）。监听 CombatEvents、`SkillManager.SkillUsed`、`TeacherPatrol.OnPatrolWarning`、`BossWeakPointCycle.LeaveStarted`（T12 新加的两个静态事件）。在设置面板注册"重置新手引导"。

### 涂鸦图鉴 `Core/CodexData.cs`、`Run/CodexTracker.cs`、`Menu/CodexPanel.cs`（T14）
- 存档 `SaveData.codex`（`enemies`：key + kills + turned；`mods`：拿到过的 RunMod.id）。敌人 key = 预制体名（小墨渍算 InkBlot）或 `Boss:类型名`；目录在 `CodexData.EnemyKeys`，**新加敌人要加进去并在 LocTable 加 `codex.<key>.name/.desc`**。
- `CodexTracker`（Main 场景自动创建）记遇到 / 击杀 / 倒戈 / 模组，一局结束、离开场景、关游戏时写盘；第一次遇到某种敌人时把它最大的精灵存成 `persistentDataPath/codex/<key>.png`，菜单读这张图。
- 模组 / 装备的图标（T24）：`Menu/CodexIcons.cs` 用代码画黑色手绘线条（128×128，透明底，按模组 id 一幅，第一次用到时画好并缓存），底下垫冲淡一半的便利贴颜色。新加模组时在 `CodexIcons.Draw` 里加一个 `case`；没加的按第一个标签画通用图案，EditMode 测试 `CodexIcons_EveryModHasDoodle` 会报出来（图片导出到临时目录 `DoodleSmoke/CodexIcons`，`_sheet.png` 是总览）。

### 字体和本地化 `Assets/Scripts/Core/`（T3）
- `UIFont`：`UIFont.Default` = 内置 `LegacyRuntime.ttf`。进场景时自动创建 `[UIFont]`（DontDestroyOnLoad），每次加载场景扫一遍全部 Text（含未激活），之后每 `UIFont.sweepInterval`（0.5 秒，实时）扫新出现的 Text：换字体，第一次碰到时按 `LocTable.StaticTexts` 把场景里写死的英文（Buy / Select / Game Over / 技能说明等，区分大小写）换成当前语言。
- `Loc`：`Get(key[, fallback])`、`Format(key, args)`、`FormatOr`、`En(key)`（英文，日志用）、`BossName(boss)`（`boss.<类型名>`）、`Language` / `IsChinese` / `SetLanguage` / `ToggleLanguage`、事件 `LanguageChanged`。查找顺序：当前语言 → 英文 → fallback → key（并警告一次）。
- `LocTable`：`A(key, 中文, 英文)` 普通文字；`S(英文原文, key, 中文)` 场景里写死的文字；`Mod(id, 中文名, 中文描述, 英文名, 英文描述)` 生成 `mod.<id>.name/.desc`。
- 语言存在 `SaveData.language`（"zh-CN" / "en"，旧存档 → 中文）。菜单右上角的 `LanguageToggle`（`MenuController` 生成）点一下切换并重新加载菜单，立即生效；战斗中没有切换入口。
- `RunMod.displayName` / `description` 是按 id 查表的属性，数字参数放 `descArgs`；`EnglishName` 给日志用。`RunLoadout.PenLabel` / `SkillLabel`（`skill.<技能名>.name`）/ `ShipLabel`（`ship.<飞机名>.name`）是界面名，`PenName` / `SkillName` 是英文名（T34 删掉了 Tool / Hull 的卡片和名字）。

### 墨线 `Assets/Scripts/Ink/`
- `InkSystem`：单例 `InkSystem.Instance`，进入场景时用 `[RuntimeInitializeOnLoadMethod]` 自动创建（场景里已有就不重复创建）。
  - **F1** 开关墨线（`inkEnabled` / `SetEnabled(bool)`）。
  - 画线键 `drawMouseButton` 默认 0（左键）；`blockOverUI`（默认 true）：鼠标在可交互的 UI（`Selectable`）上时不落笔。暂停（`timeScale = 0`）、`RunManager.IsChoosing` 时也不落笔；被挡住的这次按住要松开后才能画（不显示 "OUT OF INK"）。选卡期间 RunManager 会直接禁用 InkSystem 组件，重新启用时如果左键还按着，也要等松开。
  - 公开属性和方法：`Ink`、`IsDrawing`（当前正在画一笔）、`WaitingForRelease`、`LineMaterial`、`InkMaterial`、`SetInkStats(...)`、`AddInk(...)`、`RaycastInk(origin, dir, maxDist, out hitDist, out normal)`。
  - 可调参数：`maxInk` 12、`inkRegenPerSecond` 4、`strokeLifetime` 4、`lineWidth` 0.08、`loopDamage` 2、`autoCloseDistance` 1.2、`enemyLoopMargin` 0.5、`loopInkRefundRatio` 0.5、`loopInkRefundPerEnemy` 2 等。
  - 画圈结算后发 `CombatEvents.OnLoopClosed`（圈的顶点、圈内敌人）。
- `InkStroke`：单笔墨线，负责显示、碰撞和反射（`TryReflect`，拐角处混合法线）。创建时按 `InkSystem.CurrentPen`（= `RunStats.pen`）取外观（`InkPens` 里的 `PenStyle`：颜色、线宽/碰撞/留存/耗墨倍率）并挂上笔的效果组件 `InkPenEffect`：`PencilPenEffect`（反弹）、`FountainPenEffect`（敌人碰线受伤，不反弹、不挡激光和 Dog）、`HighlighterPenEffect`（子弹沿线滑到一端再沿切线飞出，发 `OnBulletReflected`）、`CorrectionTapePenEffect`（白墙：子弹消失、敌人被挡）、`SpicyStripPenEffect`（辣条，T35：不反弹、不反射激光和 Dog、不伤敌，红油色 + 描边 + 高光，参数 `InkPens.spicyXxx`）。画圈逻辑在 InkSystem 里；只有辣条会改画圈结算（先挑倒戈名额，见下面"倒戈"）。
- `InkGeometry`：几何工具（耳切三角化、多边形中心等）。
- `InkHud`：运行时创建的 uGUI 墨水条（Screen Space Overlay，参考分辨率 1920×1080）。
- `InkTexture`、`InkLoopEffect`、`InkCameraShake`：笔迹纹理、画圈特效、不依赖 Cinemachine 的震屏。

### 敌人 `Assets/Scripts/Enemy/`
- 接口（定义在 `BasicEnemy.cs`）：`Damage`、`Enemy.SetPosition`、`Enity.Hurt`、`Sensor.Activate`。
- `BasicEnemy`：飞到 `endPosition` 就位，之后朝向 Bait 或玩家。**死亡的统一入口是 `BasicEnemy.Die()`**（protected，生成烟雾并销毁自身），血量走 `Hurt(int)`。
- 倒戈敌人找目标用 `TargetService.NearestHostileTarget`（返回 Transform，同时考虑原阵营普通敌人和 Boss 本体 / 部位）；`NearestHostileEnemy` 仍只返回 BasicEnemy。
- 子类（`BasicEnemy` 是 abstract，完整继承关系见 3a）：`BasicShooter` → `ChargeShooter`（蓄力动画）→ `EnemyBallShooter`、`EnemyPrism` → `EnemySpread`；另有 `EnemyLaser`（可被墨线反射）、`EnemyEraser`（橡皮怪：贴线擦掉整笔）、`EnemyInkShield`（墨盾怪：只吃反弹子弹、画圈和激光）、`EnemyDog`（不射击，进入约 3 单位感应范围后蓄力冲刺，优先冲诱饵；冲刺撞敌人造成友伤；碰到墨线按法线反射，有冷却防抖；用 `SensorCollider` 感应）。
- **降落入场（T4，`Enemy/EnemyDropIn.cs`）**：刷怪（`GameController.GenerateOneEnemy`）和 Boss 召唤（Inkling / EraserKing）都调 `EnemyDropIn.Spawn(prefab, 旧出生点, 落点)`。落点由 `EnemyDropIn.PickLanding` 限制在出生区域 `EnemyDropIn.SpawnArea()` 内（T37：`endRange` 向内缩 `spawnEdgeMargin` 1.2，不贴边；关掉降落时的就位点、调试面板随机落点也走它；调试面板"点哪生成哪"只夹到 `PlayArea`），离玩家至少 `minPlayerDistance`。T21 起默认 `style = FadeScale`：敌人就在落点，`appearDuration`（1 秒）内由 `appearStartScale`（1.8）缩到 1、所有 SpriteRenderer / LineRenderer 透明度 0 → 1，脚下淡阴影（`appearShadow`）；`style = Fall` 是旧方式：落点先出现阴影由小变大（`shadowDuration` 0.9 秒），最后 0.3 秒敌人从上方落下。结束时扬灰 + 轻微震屏（`shakeCooldown` 内只震一次）。降落期间敌人脚本被禁用（不在 TargetService 里）、所有 Collider2D 关闭、`BasicEnemy.IsDropping = true`；落地后 `BasicEnemy.FinishDropIn()` 原地就位。参数在 `GameController.dropIn`（`DropInSettings`，`enabled` 关掉恢复旧的飞入）。遍历全部敌人的代码（`FindObjectsByType<BasicEnemy>` 会找到禁用的脚本）要跳过 `IsDropping`。分裂出的小墨渍 / Layered 分身仍用 `SetPosition` 弹开，不降落。
- 敌人在 `OnEnable/OnDisable` 向 `TargetService` 注册；被击杀时发 `CombatEvents.OnEnemyKilled`（飞出范围和清场不发）。
- 阵营：`BasicEnemy.Faction`（`Enemy` / `Ally`）。倒戈由 `EnemyFaction.Flip(enemy, duration)` 挂组件实现（染红、到时恢复）；子弹和碰撞是否伤玩家统一问 `CombatRules`（`IsFriendlyToPlayer`、`IgnoreHitOn`、`BulletBonusVsEnemy`、`BulletPierce`、`AllyBulletsHome`）。
- 预制体：`Assets/Prefabs/Enemy/` 下有 BallShooter、Prism、SpreadShooter、LaserShooter、Eraser、InkShield、Dog（以及测试用的 TestShooter）。

### 第三批敌人 `Assets/Scripts/Enemy/Batch3/`（T13）
- `Batch3Enemies` 代码生成模板（同第二批的做法，`ExtraEnemyRoster.Merge` 追加）；公共基类 `Batch3Enemy`（游走、受击、`FireStraight`）。
- 修正液怪 `EnemyWhiteOut` + `WhiteOutPuddle`（对象池；`InkSystem` 每帧查 `WhiteOutPuddle.BlocksDrawing`）；计算器 `EnemyCalculator`（3×5 数字点阵）；胶水怪 `EnemyGlueStick` + `GlueTrail`（全场胶水点管理器：`PlayerController.Glue`、`BasicBullet.Slow`、倒戈胶水在 LateUpdate 里缩回敌人位移）。
- 只从第 2 页出现：`SpawnSettings.MinPage`，`PageConfig.BuildSpawnSettings(base, pageIndex)` 把之前页的权重置 0。
- 子弹新接口：`BasicBullet.LaunchStraight(dir, speedMult)`：固定方向、固定倍速、立即激活（不算反弹）。

### 子弹 `Assets/Scripts/Bullet/`
- `BasicBullet`：追踪 Bait 或玩家，`lifeTimer` 到期后直线飞。离开发射者的碰撞体后才激活（tag 变成 `Bullet`），之后碰到 Enemy、Player 或 Bait 就销毁，敌人在自己的碰撞回调里扣血（友伤）。
  - 墨线钩子：`Reflect(normal, lockTime)`、`IsReflected`、`IsReflectLocked()`；`Die()` 是 public。反弹时发 `CombatEvents.OnBulletReflected`。
  - 敌方子弹走对象池；实现 `IPooledObject` 的出池/回池回调里必须把速度、伤害、阵营等状态重置。
  - 按子弹记"已处理过"的状态要放在子弹自身上并在 `ResetPooledState` 里清掉（如 `Grazed`、`ReflectBonusApplied`、`StraightDoubled`），不要用外部 HashSet 记：池化子弹回池不会变成 null（T7 修过这个 bug）。
- `BallBullet`、`PrismBullet`。

### 刷怪 `Assets/Scripts/Spawn/`
- `SpawnDirector`（纯 C#）+ `SpawnSettings`（在 GameController Inspector 里调）。按**预制体名称**匹配规则。
- 默认解锁表：BallShooter 0s/权重 3 → Prism 40s/3 → Dog 约 70s → SpreadShooter 90s/2 → LaserShooter 150s/1.5。表外的敌人（Eraser、InkShield 等）用默认值 120s / 1.5。每页由 `PageConfig` 在这份设置上派生（间隔、解锁时间缩放等）。
- `GameController` 持有 `enemyList`。**新敌人不要改场景**：把预制体加进 `Resources/ExtraEnemies.asset`（`ExtraEnemyRoster`），初始化刷怪时会按名称去重后追加到 `enemyList` 末尾；解锁时间和权重在 `SpawnSettings` 规则表里按名称配。
- 金币：开局从存档读到 `wallet`，本局 `AddMoney` 累加；`GameController.SettleWallet` 把总数写回存档，每局只执行一次。正常结算 `End()`、暂停菜单 / 结算面板的 `Back()` 和 `Restart()` 都会调用它（T6）。

### 核心服务 `Assets/Scripts/Core/`
- `TargetService`（静态）：玩家、诱饵、GameController、HealthManager、敌人列表的注册表，取代每帧 `FindGameObjectWithTag`。常用：`Player`、`PlayerTransform`、`GetAimTarget(from)`（有诱饵时返回最近的诱饵）、`NearestBait`、`NearestHostileEnemy(from, exclude)`、`EnemyCount`。属性可能为 null，要判空。
- `ObjectPool`（静态）：`Spawn(prefab, pos, rot)` 代替 Instantiate，`Release(go)` / `Release(go, deferred: true)` 代替 Destroy。池子挂在场景里自动创建的 `[ObjectPool]` 下，换场景随之销毁。组件实现 `IPooledObject` 接收出池/回池回调；`PooledParticle` 让烟雾播完自动回池。
- `GameplayInputBlock`（静态，T7）：选卡（RunManager）和课间（Intermission）暂时禁用画线和技能时共用，按引用计数 `Acquire` / `Release`，最后一个释放才恢复原状态。以后新的"暂停式"界面也请走它，不要自己保存 / 恢复 `InkSystem.enabled`。

### 局内成长 `Assets/Scripts/Run/`
- `CombatEvents`（静态事件）：`OnEnemyKilled(pos, enemy)`、`OnLevelUp(level)`、`OnBulletReflected(bullet, first)`、`OnLoopClosed(polygon, enemies)`、`OnModPicked(mod)`、`OnBulletHitTarget(target, bullet)`（子弹打中敌人/Boss，扣血前）、`OnPlayerDamaged(amount, kind, source)`（玩家受伤，kind = Bullet / Collision / Teacher / Laser / Other）；倒戈相关（T10）：`OnEnemyTurned(enemy)`、`OnAllyDamage(ally, target, amount, boss)`、`OnAllyKill(victim, ally)`（在同一次的 OnEnemyKilled 之前）、`OnAllyBurst(enemy, pos, hits)`；发事件用 `RaiseXxx`，订阅方在 OnDestroy 里取消订阅。
- `RunManager`（单例 `RunManager.Instance`，在 Main 场景自动创建）：铅笔屑经验（`PencilShaving`，靠近约 2 单位被吸）、升级、便利贴三选一（`RunUI`）。`IsChoosing` 为 true 时 `timeScale = 0`，并禁用 InkSystem 和 SkillManager，选完后下一帧才恢复。**F3** 立即升级。`RunStats` 存本局的各项倍率，`ApplyInkStats` 每帧把它写进 InkSystem。
- **兜底奖励卡**（`RunFallbackCards`，T6）：普通模组抽不满一组（包括全部拿满）时，`RunManager.NextChoices` 用兜底卡补齐：Snack Break 回血、Lunch Money 金币、Spare Cartridge 墨水上限倍率，浅蓝色便利贴，可无限次选，不进 `RunModLibrary`、不出现在结算 MODS 列表。数值在 `RunManager.fallbackCards`（`FallbackCardTuning`：enabled、healAmount 1、coins 20、inkCapacityBonus 0.1）。
- `RunMod` / `RunModLibrary`：纯 C# 模组定义（id、名字和描述（走本地化表 mod.<id>.name/.desc）、前置条件、最大层数、`Apply(RunStats)`，可继承覆写 `OnApply` / `IsAvailable`），`Draw(stats, count, rng)` 抽卡（和超级模组共用 `RunMod.DrawFrom`）。运行时效果组件继承 `RunModEffect`（见 3a）。
  - 第一批：Long Refill、Quick-Dry Ink、Thick Marker → Speed Strip → Split Nib、Loop Practice → Blackout、Paper Armor（最多 3 层）。
  - 第二批（倒戈，T35 起都要先选辣条笔）：辣条 → 加辣（Red Ink）/ Whole Class → Yearbook；Heavy Ink → Bleed Through；Graze Refill；Paper Armor → Double Tape。
  - 第三批主题模组（老师巡视，`Run/Batch3/ThemeMods.cs`，只订阅 TeacherPatrol 的事件）：Act Natural → Desk Cover → Passing Notes。Passing Notes 通过 `CombatRules.EnemyFireHeld` / `HoldFire(enemy)` 让敌人停火（`BasicShooter.SpawnBullet`、激光、课本骑士、图钉怪里各有一行检查）。
- **倒戈（T10；T35 改由辣条触发）**：用辣条画圈时，`InkSystem.ResolveLoop` 先调 `RunManager.FlipEnemiesInLoop` 挑名额（离圈心近的优先，一次最多 `flipCap` 个，再受 `maxFlipsPerLoop` 限制；空名额不够时按 `EnemyFaction.TurnOrder` 挤掉最早倒戈的，被挤掉的走 `BreakAndBurst`：爆开、给一次金币、消失——12-11 第 54 条），被选中的挂 `EnemyFaction`、这次不掉血不给钱，其余照常扣血；然后设 `LoopFlipsResolved`，随后的 `OnLoopClosed` 不再重复处理。`RunStats.flipOnLoop`（调试开关）= 旧规则（先扣血，活下来的倒戈）。Graffiti Turn 模组已删（常量 `RunModLibrary.GraffitiTurn` 标了 Obsolete）。One-Stroke Art 的 `LoopZone` 不看笔、不受上限限制。时长 `RunStats.flipDuration`（6 秒）、同时上限 `flipCap`（默认 4）；其余参数都在 `RunManager.ally`（`AllySettings`，`AllySettings.Current` 读取）。
  - 统一标记：染蓝（`allyColor` / `tintStrength`）+ 身后放大剪影描边 + 头顶小星星（`AllyVisualPiece`，主人倒戈结束或被复制出来时自毁），最后 `blinkTime` 秒闪烁。
  - 结束时 `burstOnEnd`（默认开）：`AllyInkBurst.Explode` 对半径内原阵营敌人 `HurtByAlly`、对 Boss 本体/部位走 `TakeBossHit`（来源 Other，弱点不吃），特效 `AllyInkBurstFx`（对象池），然后 `BasicEnemy.Vanish()`（不算击杀，照常掉铅笔屑）。爆开消失前 `EnemyFaction.PayBurstCoins` 给一次金币 = 这只敌人的 `money`（12-11 第 48 条：倒戈那一刻不给，到时爆开 / 骑士护盾碎掉 `BreakAndBurst` 时给，每只只给一次；倒戈期间被打死的按原来的受击规则给，不再多给）。关掉 = 变回敌人，不给。
  - 伤害归属约定：倒戈敌人的子弹设 `BasicBullet.Shooter`；敌人的受击回调用 `HurtFrom(d, collider)`（是倒戈子弹就走 `HurtByAlly`）；冲撞 / 激光 / 爆开直接 `HurtByAlly(d, ally)`；打 Boss 时自己发 `CombatEvents.RaiseAllyDamage`。新敌人照这个写，倒戈统计才完整。
  - 各敌人：射手类朝最近敌人/Boss 部位开火；Dog 反复冲撞（`dogDashTime` 后停下重找目标）；墨渍冲撞；课本骑士 = 飞船旁的移动护盾（`knightBlocks` 发后碎掉提前爆开）；图钉怪在敌人最密处加速布雷；橡皮怪追着擦敌方子弹（没子弹时开火）。
  - 模组：Overtime 拖堂（时长 +2）、Study Group 学习小组（上限 +1）、Leaky Pen 漏墨钢笔（爆开伤害 +1、半径 ×1.25，`RunStats.allyBurstDamageBonus` / `allyBurstRadiusMult`），都要辣条，各 2 层。
- **超级模组**（`Run/Batch3/RunSuperMods.cs` + `SuperModRunner.cs`）：升到 `RunManager.superModLevels`（默认 10/20/30）级时那次升级改为粉色便利贴三选一（`RunStats.pendingSuperPicks`，**F6** 直接给一次）；每个只能选一次。Doodle Master（子弹 1 秒后变友方，`BasicBullet.TurnFriendly`；刷怪间隔走 `GameController.ModSpawnIntervalMultiplier`）、One-Stroke Art（画圈留下 `LoopZone` 倒戈区）、Ruler & Compass（`InkStroke.Straighten`，直线反弹伤害翻倍）、Carbon Copy（`CarbonCopyClone` 镜像分身 + 镜像墨线；子弹用 `TargetService.GetAimTarget(from, seed)` 在玩家和分身间二选一）、Passed Note Network（前置 Passing Notes，在 ThemeMods 里）。
  - 子弹新钩子：`BasicBullet.CopyActive(list)`（激活子弹登记表，代替 FindObjectsByType）、`Age`、`AimSeed`、`Slow(factor, duration)`、`TurnFriendly(homing, tint)`；`InkSystem.CurrentStroke`；`HealthManager.Shield`。
- 结算面板显示 "LEVEL n   PEN / SKILL / SHIP"（`run.loadout`：笔、菜单技能、菜单飞机，T34）和 "MODS: ..."；Restart 后清空。
- **装备槽**（`RunLoadout.cs`，task/loadout-pens；**T34 起局内只剩 Pen**）：第 1 次升级选笔（`RunStats.loadoutStep`，`RunLoadout.Order` = { Pen }），之后抽普通模组。卡片复用 `RunMod`，带 `slotLabel`（"PEN"），不在 `RunModLibrary` 里。数值在 `RunManager.loadout`（`LoadoutTuning`）。
  - Pen → `RunStats.pen`（四支：钢笔 / 荧光笔 / 修正带 / 辣条 `PenType.SpicyStrip` = 4，T35）。**技能和飞机只在主菜单选**：技能 = 存档 `activeSkill`（局内不再覆盖，`RunStats.toolSkill` 已删除）；`RunStats.hullTrait` 开局写成存档 `activeShip`（飞机名）。
  - 飞机自带的特点在 `RunManager.shipTraits`（`ShipTraitTuning`）：UFO 开局 `RunStats.hitboxScale` = `ufoHitboxScale`（0.6），`RunManager.ApplyHitbox` 缩放受击碰撞体（`HitboxApplied` 是已应用的值）。菜单 UFO 属性面板下多一行「受击判定更小」（`Menu/ShipTraitNote.cs`，`RunLoadout.ShipTraitText`，代码生成）。旧的 Paper Plane / Pencil Tank 已删除；图鉴旧存档里的 `tool_` / `hull_` 键留着不读。
  - RunMod 前置条件"需要某支笔"：在 prerequisites 里写 `RunModLibrary.PenReq(PenType.Highlighter)`（即 `"pen:highlighter"`，`RunStats.Has` 按当前笔判断）。

### 老师巡视 `Assets/Scripts/Classroom/`
- `TeacherPatrol`（单例，Main 场景自动创建）：开局 30 秒后每 25–45 秒一次。预警（屏幕一侧阴影、"TEACHER IS COMING"，约 2 秒）→ 注视（"LOOKING..."）期间移动超过 `moveThresholdPerSecond` 或正在画线（`InkSystem.IsDrawing`）就被抓，每次巡视最多抓一次。被抓后不再直接扣血，而是扔粉笔擦（T5）。
- 静态事件：`OnPatrolWarning`、`OnPatrolLookStart`、`OnPatrolLookEnd(bool caught)`、`OnCaught`。Boss 战期间挂起。**F2** 开关。`CaughtCount`：本局被抓次数（整局累计，翻页不清零），HUD 在状态行上方显示"被抓 n 次 · 下次扔 m 个板擦"。
- `TeacherStrike`（T5，TeacherPatrol 自动添加在同一物体上）：本局第 n 次被抓连续扔 n 个粉笔擦（`maxStrikes` 5，间隔 `strikeInterval` 0.4 秒）。每个先在锁定位置显示预警圈（`warningDuration` 1 秒，面积 = 屏幕的 `screenAreaFraction` 0.25），落地时伤害圈内的玩家（`TakeHit(1, "Teacher")`，受击无敌照常生效，Desk Cover 照常生效）、普通敌人（`Hurt(2)`，含倒戈中的）、Boss 本体和部位（`TakeBossHit`，来源 `BossDamageSource.Teacher`，原始 3）。第 1 个瞄准玩家当时的位置，之后瞄准"位置 + 速度 × 0.5 秒 + 随机偏移 1.2"。`useStrike` 关掉恢复旧的直接扣 `caughtDamage`。表现在 `ChalkStrikeFx`（走 ObjectPool，贴图 `ChalkSprites` 代码生成）：粉笔擦从老师阴影那一侧飞来，落地震屏 + 粉笔灰。**F8** 模拟一次被抓（Boss 战中也能用，方便测 Boss 伤害）。

### 纸页与 Boss `Assets/Scripts/Pages/`、`Assets/Scripts/Boss/`
- `PageDirector`（单例）：一局 4 页。每页：普通阶段（默认 150 秒，按 `PageConfig` 重建刷怪）→ 清场阶段（停刷，等场上清空，最多 10 秒后强制清场）→ Boss 阶段 → "PAGE CLEAR!" → 翻页（清墨线、子弹、残余敌人，墨水回满，铅笔屑保留）→ 下一页。第 4 页打完显示 "CLASS DISMISSED!" 并结算。**F4** 跳到本页 Boss（Boss 战、翻页、暂停、选卡时无效）。
- `PageConfig`：每页的时长、刷怪间隔倍率、解锁时间倍率、同屏上限加成、高峰参数；`CreateDefaults()` 给出 4 页默认值。Boss 血量 = `bossBaseHealth × (1 + bossHealthGrowthPerPage × 页序号)`（第 1 页 40，第 4 页 76）。
- `PageHud`：页码和倒计时、Boss 名字和血条、翻页遮罩（全部 `raycastTarget = false`）。
- **课间选路**（`Intermission` + `IntermissionUI`，task/intermission）：PageDirector 在 Awake 时挂到自己身上。第 1–3 页 Boss 死后 "PAGE CLEAR!" 停顿结束 → `Intermission.Run(页)`（暂停、禁用 InkSystem/SkillManager、清敌方子弹，"BREAK TIME" 随机 3 个节点：Snack Shop / Desk Mate / Swap Paper / Nap）→ 等 Desk Mate 给的额外选卡选完 → 才发 `PageTurnStarted`（卷页）。最后一页不出课间。"下一页"修正（敌人 +20%、射手/冲撞偏向、纸面样式、精英概率加成）按页序号记在 Intermission 里，`BeginPage` 调 `ApplyToPage` 套到刷怪设置上；纸面样式通过 `PaperTextureFactory.StyleOverride`。铅笔屑余额 = `RunManager.TotalShavingsCollected` − 已花掉的（不扣经验）。
- **敌人按页加血 + 精英词缀**（`EnemyPageScaling` + `EliteAffix`）：`BasicEnemy.SpawnInitialized`（第一次 OnEnable，Instantiate 内同步）时生命 += `pageHealthBonus[页]`（默认 0/1/1/2），再按概率挂 `EliteAffix`（第 2 页起 10%，每页 +5%；Bold / Sketchy / Layered / Crayon）。F9 的敌人生命倍率在这之后乘上。从场上敌人 Instantiate 出来的分身（墨渍分裂、Layered 分裂）带序列化标记，不再加血、不再掷词缀；复制来的 `EliteAffix` 在 Awake 里自行还原并移除。精英击杀经验 ×2 走 `RunManager.KillXpMultiplier`。**F7** 循环强制词缀。
- **Boss 伤害模型**（`Boss/BossDamage.cs` + `PageBoss`，T1 `task/boss-damage-model`）：Boss 本体（`PageBoss`）、部位（`InklingTentacle`、`PencilTurret`）实现 `IBossTarget`（`Zone` Body / Part / WeakPoint、`CanBeHit`、`AimTransform`、`OverlapsLoop`、`TakeBossHit(BossHitInfo)`），启用时登记到 `TargetService`（`RegisterBossTarget`、`CopyBossTargets`）。伤害来源：子弹（`BossDamage.HitByBullet`）、画圈（`InkSystem.ResolveLoop`）、LaserShooter 激光、被墨线反弹（`EnemyDog.InkBounced`）或倒戈的 Dog 冲撞、倒戈墨渍冲撞、直尺激光反射。
  - 本体：`BodyHealth` / `MaxBodyHealth`，伤害 × `bodyDamageMultiplier`（0.1）最少 `minBodyDamage`（1）；血条（`HealthRatio`）只显示本体。子类实现 `Die`，可重写 `OnBodyDamaged`（表现）、`AcceptBodyHit`（橡皮王的背面判定）、`BodyHittable`（T2 离场时关掉）。
  - 弱点钩子：`DamageWeakPoint(hit)`（不乘倍率，默认伤害 `WeakPointDamage` = 本体最大血量 × `weakPointDamageFraction` 0.25）、`BossHitZone.WeakPoint`。
  - **弱点流程（T2）**：`BossWeakPointCycle`（PageBoss.OnEnable 自动挂上）订阅露出请求：离场预警（Boss 停下发抖、横幅"它要溜了！"，0.9 秒）→ 飞出画面上方（0.6 秒）→ 场上只留弱点 `BossWeakPoint`（原地不动、不攻击、无碰撞体，倒计时圈，4 秒）→ 结果（0.5 秒）→ 回场预警（原位出现红圈，0.8 秒）→ 飞回（0.6 秒）。**被自己打中先晕住（T33）：**露出原因是 `LaserReflected`（铅笔的直尺激光 / 红笔的叉被墨线反射回去打中自己）时，先进 `State.SelfHitStun`（`weakPoint.selfHitStunDuration` 2.5 秒，0 = 关；原因和时长由 `PageBoss.SelfHitStunFor(reason)` 决定，子类可重写）：Boss 原地轻晃（`selfHitStunShake`）、头顶转 3 颗星星、横幅"打到自己了！"；`WeakPointBusy` = true、`SelfHitStunned` = true、`IsAway` = false（照常挨打），已经在放的激光（RulerLaser 自己的 LateUpdate）/ 叉和零分圈（红笔 Update 里 `SelfHitStunned` 时继续 Tick）照常播完，不开始新攻击（开始时调 `OnSelfHitStunStart`：铅笔停扇面，红笔收预警、画勾停下）；期间新的露出请求忽略；晕完直接进离场预警（不看 cooldown；此时不能离场——例如铅笔在转身——就回 Present 并排队一次、不再晕）。`LeaveStarted` / `OnLeavingPage` 仍在真正进入 LeaveWarning 时触发。弱点只认画圈且只能圈一次：圈中扣本体最大血量 × 0.25；圈空（`CombatEvents.OnLoopClosed` 时没圈到）或超时都算用掉。离场到回场期间 `PageBoss.IsAway` = true（本体 `CanBeHit` 和部位的 `CanBeHit` 都为 false，Boss 碰撞体关闭）；整个流程 `WeakPointBusy` = true（三个 Boss 的 Update 直接返回，触手 / 炮台停火，召唤、激光、冲刺计时暂停）。流程中再来的请求忽略；Boss 暂时不能离场（`CanLeavePage`：入场、铅笔转身）或刚回场 1 秒内的请求排队一次。兜底：每阶段（Enraged 变化时重新计）20 秒没露出过就强制露出（`BossExposeReason.Forced`），Boss 可以用 `AllowForcedExpose` 关掉（T22：墨水瓶第一阶段默认关）。参数在 `PageBoss.weakPoint`（`WeakPointTuning`）。子类钩子：`CanLeavePage`、`WeakPointLookFor(reason)`、`OnLeavingPage`（橡皮王结束冲刺、铅笔取消激光）、`OnReturnedToPage`。弱点外观 `WeakPointSprites` 代码生成：橡皮屑芯 / 眼睛（打断触手）/ 瓶塞（Dog 撞瓶身）/ 断笔芯。**F10** 让当前 Boss 立即露出弱点。
  - 露出弱点事件：`PageBoss.WeakPointExposeRequested(boss, reason)` + `CombatEvents.OnBossWeakPointExposeRequested`；原因 `BossExposeReason`：PartBroken / PartDamage（`partDamageExposeThreshold`，默认 0 = 关）/ DogRams / LaserReflected / BackHits / WallStun。`logWeakPointEvents` 打印到 Console。另有 `PageBoss.Damaged` 事件。
- **Boss 移动方式轮换（T38）**：`PageBoss.moveVariety`（`BossMoveVariety`：`enabled`、每种方式持续 `minDuration`–`maxDuration` 8–13 秒、原来那种的权重 `originalWeight` 1.5）+ `BossMoveSwitcher`（`Boss/BossMoveVariety.cs`）。子类在"正常移动"的那一帧调 `TickMoveMode(dt)`，换方式时 `OnMoveModeChanged`；入场、弱点流程（含晕住）、冲刺 / 发晕、激光预警和发射、叉 / 零分圈 / 画勾、转身期间都不调，所以不计时也不切换。各 Boss 的方式（开关、权重和参数在各自的"移动方式"分组）：橡皮王 `Rows`（原来的三行）/ `Zigzag`（上下两行之间 W 形）/ `ChaseRow`（只扫离玩家最近的那一行，每到一端重挑）；铅笔母舰 `Patrol` / `Dip`（压到 `dipHeight` 0.65 停 2 秒再升回，只在第一阶段）/ `Surge`（速度 ×(1±0.6) 起伏、偶尔掉头）；墨水瓶 `Hold`（滑回原位不动）/ `Drift`（上半区 0.65–0.85 高度里慢飘）/ `Relocate`（1.8 秒滑到上半区另一个点停住）；红笔老师 `Patrol` / `Arc`（中间比平时低 `arcDepth` 1.2 的弧）/ `Hop`（随机换个横向位置停 1.2 秒）。弱点流程离场时记的是当时位置、回场回到那里，再接着当前方式走。调试面板 Boss 页：`Move: 方式 (剩余秒)`、"Vary" 开关、"Next move"。
- Boss 按页配置：`PageConfig.bossId`（默认第 2 页 `Inkling`，第 3 页 `PencilCarrier`，其余 `EraserKing`）→ `BossRegistry.Spawn(id, BossSpawnContext)`。Boss 都继承 `PageBoss`（`DisplayName`、`HealthRatio`、`Enraged`、`Defeated` 事件）；加新 Boss = 继承 `PageBoss` + 在 `BossRegistry` 静态构造里 `Register`。**Shift+F4** 在 `debugJumpPageNumbers`（默认 2、3）里轮流跳到那一页的 Boss；**Shift+数字** 直接跳到第 n 页的 Boss。
- `Inkling`（第 2 页）：倒扣的墨水瓶停在中上部，4 条触手（`InklingTentacle`，各 10 血）是独立受击部位，每 3 秒从末端吐染黑的 BallShooter 子弹（独立对象池）。**T22：**按已断触手数分档升级攻击（`rageByBroken`：吐弹更快、一次多颗扇形、断 2 条起瓶身喷扇形墨点并有 0.5 秒预警，每秒墨点数 1.33 → 2.5 → 3.0 → 3.4 → 第二阶段 3.5）；第一阶段只有打断触手才露出弱点（不按累计伤害，`forcedExposeInPhaseOne` 默认关）。本体 30 血，任何阶段都能受伤（很少）；触手全断进入第二阶段，每 8 秒喷墨团（`InklingSplat`，只挡视线）、每 10 秒召唤 2 只 Dog；被反弹 / 倒戈的 Dog 撞瓶身累计 `dogRamsToExpose`（3）次请求露出弱点。贴图由 `BossDoodle` 程序生成。
- `PencilCarrier`（第 3 页，task/boss-pencil）：横躺的大铅笔（`PencilDoodle` 程序生成贴图）在纸面上部左右移动，身下 4 个卷笔刀炮台（`PencilTurret`，各 8 血）每 2.5 秒发三棱镜弹（借 Prism 预制体的子弹，走对象池；**T22：**速度 × `prismSpeedMult` 0.5，即 20 → 10；开火前 `turretTelegraph` 0.5 秒显示收缩红圈 + 瞄准线，`ShotTelegraph`）；本体任何阶段都能受伤（很少）；打掉炮台、反射回来的激光打中本体都请求露出弱点。直尺激光（`RulerLaser`）每 10 秒：笔尖朝玩家画 1.5 秒预警线 → 1 秒激光，伤玩家、摧毁经过的炮台、碰墨线反射。第二阶段笔尖朝下、每 4 秒 5 发扇面（开火前 `fanTelegraph` 0.6 秒预警，每发一条瞄准线）、激光 6 秒一次；本体 40 血，被反射回来的激光打本体（两个阶段）原始伤害 5 × 本体倍率。激光折线计算在 `Enemy/LaserPath.cs`（EnemyLaser 也改用它）。
- `EraserKing`：第 1 页（第 4 页只在调试面板关掉红笔老师开关时出现，12-11 起第 4 页默认是红笔老师）。复用 Eraser 预制体并放大约 3 倍；在上、中、下三行来回移动；只有背面能受伤（正面挡弹并闪蓝；激光、冲撞也按来向判断，画圈不判断）；擦墨线和正面扫过的子弹；每 6 秒召唤 2 只 BallShooter（上限 6）；半血后狂暴（" - ENRAGED"，移速约翻倍）；受到 `dashHitsToTrigger`（8）次攻击后蓄力冲刺（T22；背面命中和正面挡下都算，冲刺 / 发晕 / 离场期间不计，冲刺后清零；旧的每 12 秒冲刺 `enableTimedDash` 默认关），撞到活动范围边缘发晕 2.5 秒（T1 新增）。反弹子弹背面命中累计 5 次、撞墙发晕各请求一次露出弱点。

### 存档 `Assets/Scripts/Save/`
- `SaveSystem`（静态）：唯一的存档入口，JSON 存在 `persistentDataPath/save.json`，写入是原子的（`.tmp` 替换，旧文件留 `.bak`）。常用：`Data`、`Coins`、`SetCoins`、`TryBuyShip`、`TryBuySkill`、`TryUpgradeShipStat`、`GetUpgradePrice`、`SelectShip`、`SelectSkill`、`Save`、`DeleteSave`。
- `SaveData`：`CurrentVersion = 1`。新增字段要给默认值；结构不兼容的改动要加版本号并在 `SaveSystem.Upgrade` 里写迁移；不要重命名或删除已有字段。
- 没有 `save.json` 时，第一次会从旧 XML 迁移（`LegacySaveImporter`）；之后再没有存档就用默认值。
- **`Assets/StreamingAssets/data.xml` 现在只是只读的默认模板**（价格、属性配置；进度清零），运行时不再写它。`Assets/data.xml`、`Assets/dataClean.xml` 是历史遗留。
- 编辑器菜单 Tools/Doodle：Open Save Folder / Delete Save / Delete Save And Re-migrate Legacy XML。
- `ShipSaveData`：墨水上限和墨水恢复的等级。

### 每局记录与调参 `Assets/Scripts/Debug/`
- `RunLogger`（Main 场景自动创建 `[RunLog]` 物体）：只订阅事件、轮询只读状态，不改玩法。一局结束（`GameController.IsEnded`；最后一页 `Finished` 算通关，否则算死亡）时把 `RunRecord` 写成 `persistentDataPath/runs/run_时间戳_结果.json`。墨线长度读 `InkSystem.TotalInkDrawn`；击杀来源靠 `OnBulletHitTarget` 和同帧的 `OnEnemyKilled` 匹配，画圈击杀在 `OnLoopClosed` 里改判。笔：一局结束时从 `RunManager.Stats`（`pen`、`penChosen`）读取；`tool` 记菜单技能、`hullTrait` 记飞机名（T34，CSV 列名不变）。倒戈统计（T10）：`alliesTurned`、`killsByAlly`、`allyKillsByType`、`allyDamageToEnemies` / `allyDamageToBoss`、`allyBursts` / `allyBurstHits`。
- `TuningPanel`：**F9** 开关的 OnGUI 面板，显示页码、时长、等级、同屏敌人和子弹数；三个本局有效的倍率：刷怪间隔（`GameController.SpawnIntervalMultiplier` → `SpawnDirector.SetIntervalMultiplier`）、普通敌人生命、墨水上限（乘到 `RunStats.inkCapacityMult`）。面板打开时设置 `InkSystem.ExternalInputBlock`，不能画线。
- 编辑器菜单 Tools/Doodle：Open Run Logs / Summarize Run Logs（`RunLogCsv` 汇总成 runs/summary.csv，每局一行）。
- 新增的统计钩子：`PlayerCollider.TakeHit(d, kind, source)`（后两个参数可省略，只用于统计；老师传 "Teacher"，激光传 "Laser"）。新敌人如果自己写子弹碰撞回调，请在扣血前调用 `CombatEvents.RaiseBulletHitTarget`，否则它的反弹击杀会算进 "other"。

### 玩家 `Assets/Scripts/Player/`
- `PlayerController`（abstract；Rocket / Plane / UFO 子类，见 3a）：飞船实时跟随鼠标。胶水（`Glue(maxSpeed, duration)`）里限速；离开胶水后以 `glueCatchUpSpeed`（18）追上鼠标，不瞬移（T15）。`IsLagging` 时 `IntendedPosition` 是鼠标位置，TeacherPatrol 按它判断"移动"，飞船自己追鼠标不算动。
- `PlayerCollider`（受击 + 无敌时间 1 秒；**非碰撞伤害走 `PlayerCollider.TakeHit(int)`，会遵守无敌**）、`HealthManager`（生命和护盾 UI；`Damage(int)` 本身不检查无敌）。

### 技能 `Assets/Scripts/Skill/`
- `SkillManager`：**右键**释放（`skillMouseButton` 默认 1），只看冷却，不扣金币；暂停时不释放，选卡期间被 RunManager 禁用。
- `SkillBait` / `Bait`（tag `Bait`，吸引子弹和敌人朝向）、`SkillShield`、`SkillInvensible`，都继承 `SkillBase`（冷却和遮罩在基类，见 3a）。

### 菜单 `Assets/Scripts/Menu/`
- `MenuController`、`Ships` / `AttributeController` / `AttributeUI`（属性星级，`AttributeUI.Upgrade`）、`Props` / `PropController`（技能商店）。全部读写 `SaveSystem`。
- `ShipUpgradeShop`：MenuController 在 Start 时挂上，在 Ink / Ink Regen 两行星级右侧生成 "+价格" 按钮（满级 "MAX"、金币不够置灰、未解锁飞船隐藏），购买走 `SaveSystem.TryUpgradeShipStat`。
- 菜单购买飞船和技能的问题已在 `task/fix-menu-buy` 修复（待试玩确认）。

### 操作和调试键
- 鼠标移动 = 飞船移动；**左键按住画线**；**右键放技能**；`Esc` 暂停；选卡时 `1/2/3` 选卡。
- 调试：`F1` 墨线开关；`F2` 老师巡视开关；`F3` 立即升级；`F4` 跳到本页 Boss；`Shift+F4` 第 2、3 页 Boss 轮流；`Shift+1~9` 跳到第 n 页 Boss；`F5` 循环切换笔（含辣条）；`F6` 超级模组选择；`F7` 循环强制精英词缀；`F8` 模拟被老师抓（扔粉笔擦）；`F9` 调参面板；`F10` 当前 Boss 立即露出弱点。课间：`1/2/3` 选、`Backspace` 返回。
- **调试面板（T19）：**按 `` ` `` 或 `F12` 打开 / 关闭（`DebugTools/DebugPanel.cs`，只在编辑器和 Development Build 里自动生成，英文界面）。打开时屏蔽画线和技能，默认暂停游戏（"Pause on open" 可关）。页签：
  - **Mods**：搜索 / 筛选（普通、超级、装备）全部模组，`+` 获得或叠层、`-` 移除一层（用新 RunStats 重放其余模组）；"Max all normal mods" 一键拿满普通模组；"Pen: next" 切笔，笔卡也在列表里（筛选 "Pens"）；状态行 Pen / Skill / Ship（T34）。
  - **Enemies**：选任意敌人（含第二、三批），在随机落点生成或切到 "Spawn" 后在游戏画面里点哪生成哪；可选是否播放降落、强制精英词缀；"Ally" 模式点敌人让它倒戈，"Turn ALL to allies" 全部倒戈（无视上限）；"Kill" 模式点哪个移除哪个；清敌人 / 清子弹。
  - **Boss**：跳到第 n 页 Boss；立即露出弱点；"Self-hit stun"（模拟被自己的激光打中，T33）；设置本体血量；打断墨水瓶第 n 条触手 / 铅笔母舰第 n 个炮台；橡皮王立即冲刺撞墙。
  - **Timing**：模拟被抓（1–5 个板擦）、老师立即巡视、立即升级、立即进课间、立即翻页（跳过课间）、游戏速度 0.25 / 0.5 / 1 / 2、暂停时单步 1 / 10 帧。
  - **Player**：无敌、满血、加金币、加铅笔屑、无限墨水。
  - **Info**：倒戈数 / 上限、敌人数、子弹数、页面阶段、Boss 血量和弱点状态、老师状态和被抓次数、墨水、timeScale；勾 "Info overlay when closed" 后关掉面板也在左上角显示。

### 自动冒烟测试 `Assets/Tests/`、`DebugTools/SmokeScenarios.cs`（T23）
- 用 Unity Test Framework（`com.unity.test-framework` 1.6.0）。测试程序集引用不到 Assembly-CSharp，所以场景逻辑写在游戏程序集的 `SmokeScenarios`（只在编辑器 / Development Build 编译），测试用反射调用。
- **PlayMode（5 个）**：`MenuFlow`（设置、图鉴开关，切英文再切回中文，开始游戏进入 Main）、`Battle60`（无敌下正常刷怪 60 秒，含降落、老师张望、板擦 1–5 个）、`AllyAll`（每种敌人倒戈，等墨水爆开）、`Bosses`（4 页 Boss 依次：弱点圈中 / 圈空 / 超时，打断全部触手 / 炮台，橡皮王冲刺撞墙，打死 → 翻页 → 课间自动选 → 下一页，最后一页结束本局）、`TimeScaleInterleave`（同帧击杀顿帧 + 选卡 / Esc / 课间翻页 / 选卡中暂停，最后 timeScale 必须回到 1）。跑的时候游戏 3 倍速。
- **自动验收（T27，`DebugTools/AcceptanceScenarios.cs`、`Tests/PlayMode/AcceptancePlayModeTests.cs`）**：测试名前缀是 ACCEPTANCE 节号，例如 `S25_WeakPointRules`（圈中扣 25%、圈空 / 超时不扣、离场打不到、暂停时计时停住）、`S40_InklingRules`（不断触手不露出、断一根立刻露出、每档弹幕量不下降）、`S40_EraserKingDash`、`S23_TeacherStrikes`、`S28_AllyRules`、`S38_ShootersDontHitThemselves`、`S24_DropInRules`、`S21_CoinsSettleOnce`、`S21_FallbackCards`、`S32_CodexCounts`、`S20_BossDamageModel`；EditMode `S29_SettingsLanguageTutorial_RoundTrip`。ACCEPTANCE 里对应条目标了〔自动：测试名〕。以 `P` 开头的是 PLAYTEST 决定点（`P37_Page4Defaults`、`P48_AllyCoins`、`P54_AllyCapReplace`，对应 ACCEPTANCE 第 49 节）。新加规则时优先往这里加一个场景，而不是往 ACCEPTANCE 加人工条目。
- **EditMode（3 个）**：旧存档读入后新字段是默认值；`LocTable` 每行中英文都有、代码里 `Loc.Get / Format("key")` 的 key 都在表里；Build Settings 里 Menu = 0、Main = 1。
- 任何 Error / Exception 日志都会让测试失败，并打印完整调用栈。测试期间存档、每局记录、图鉴写到系统临时目录 `DoodleSmoke/<测试名>`（`DataPaths.RootOverride`），**不会碰你的真实存档**。
- **在编辑器里跑：**Window → General → Test Runner，PlayMode / EditMode 页签点 Run All。
- **命令行跑（先在 Unity 里关掉这个工程，或者用一份工作树拷贝）：**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe" -batchmode -projectPath "D:\Github\Unity\Doodle Spaceship" -runTests -testPlatform PlayMode -testResults "$env:TEMP\playmode.xml" -logFile "$env:TEMP\playmode.log"
```

  EditMode 把 `PlayMode` 换成 `EditMode`。结果看 xml 里 `<test-run ... passed= failed=>`，失败原因在 `<failure><message>`；`[Smoke]` 开头的日志是进度。本机一次：EditMode 约 10 秒、PlayMode 约 2 分钟（不含首次导入）。
- 跑完 Unity 可能顺手改写 `ProjectSettings/TimeManager.asset`、`SceneTemplateSettings.json`（新版本的格式），不用提交。

### 第 4 页新内容的开关 `Pages/Page4Options.cs`（T29、T30；12-11 起默认全开，PLAYTEST 第 37 条）
- `RedPenBoss`：第 4 页 Boss 换成 `Boss/RedPenGrader`，试卷上多红笔痕迹。`Enemies`：`TapeRacer`、`MultipleChoice` 加入第 4 页刷怪（进入第 4 页时生效）。
- 默认值只看 `Page4Options` 里的 `DefaultRedPenBoss` / `DefaultEnemies`（现在都是 true）。在调试面板 Boss / Enemies 页可以取消勾选，本次运行里重开一局也保持关闭，退出 Play / 重启游戏恢复默认（打开）。
- 不存档：PlayerPrefs 和存档里都没有这两个开关，不会被旧存档盖掉。`PageDirector.useRedPenBoss` / `usePage4Enemies` 保持 false（读取时和静态值取或，勾上等于强制打开，调试面板就关不掉了）。
- 测试：`RedPenSwitch`、`Page4EnemySwitch` 检查"默认开"并对比关 / 开两种状态，`Page4Defaults`（P37）检查不碰开关时第 4 页就是红笔老师 + 两种新敌人。
- 两种敌人总在 `enemyList` 里（调试面板能生成），靠 `SpawnSettings.DefaultRules` 里的权重 0 保证不刷出来，**不要删那两行**：查不到规则的敌人会用默认权重 1.5。
- 选择题的假子弹是 `FakeBullets`（没有碰撞体，不是 `BasicBullet`），所有子弹系统都看不到它；需要清子弹的地方要另外调 `FakeBullets.ClearAll()`。

### 性能压力测试 `DebugTools/StressScenarios.cs`、`Tests/PlayMode/PerfStressTests.cs`（T28）
- `PerfStressTests.Stress60` 标了 Explicit，**不进 Run All**。需要时在 Test Runner 里选中它单独跑（约 90 秒），或者命令行加 `-testFilter PerfStressTests`。
- 场景内容：
  - 模组全拿，子弹补到 320 颗、敌人补到 32 个。
  - 飞船由 `DebugSteer`（测试用的假鼠标，正常游戏里一直关着）控制，自动画圈、画线挡子弹。
  - 每 2.5 秒策反 4 个敌人（到期墨水爆开），每 12 秒老师扔板擦。
- 先测 60 秒帧时间和每帧 GC，再开 Profiler 20 秒按脚本统计耗时和 GC。报告写到 `%TEMP%\DoodleSmoke\perf-report.md`。
- 12-06 的结果和优化建议在仓库外的 `D:\Github\Unity\_reports\perf-T28.md`：
  - 编辑器里平均 6.7 ms/帧，P99 13 ms。
  - 每帧 GC 从 42.5 KB 降到 17.5 KB。
- 12-07 跟进（T31），报告在 `_reports/perf-T31.md`：
  - 1.5–2 MB 的大分配来自第一次扔粉笔擦、第一次倒戈爆开时现画贴图；`Visual/SpritePrewarm.cs` 改成进场景时先画好。
  - 成批击杀时一帧几百 KB，来自 `GetComponent` 找不到组件时的编辑器分配，改用 `TryGetComponent`。
  - 打击反馈特效同时最多 `FeedbackSettings.maxActiveFx`（300）个，0 = 不限。
  - 找大块分配用 `PerfStressTests.AllocHunt`（Explicit，约 2 分钟），列出每个大分配帧的调用栈，写到 `%TEMP%\DoodleSmoke\perf-alloc.md`。
  - 粒子数量、子弹图层会影响表现或要改预制体，没动。
- 写新的每帧代码时注意：
  - 比较 tag 用 `CompareTag`，不要用 `.tag ==`（后者每次分配一个字符串）。
  - 经常找不到组件的地方用 `TryGetComponent`。
  - 每帧遍历子弹 / 敌人用 `BasicBullet.CopyActive`、`TargetService.CopyEnemies` 配复用的列表。

## 3a. 代码架构 / 如何扩展（基类整理）

五类玩法对象各有一个基类，新增内容时继承它、覆写少量扩展点即可。基类和扩展点都写了中文 `/// <summary>` 注释，下面是索引。
**Unity 注意事项**：MonoBehaviour 的类名必须等于文件名；不要改名或移动已有脚本（`.meta` 的 GUID 绑着预制体 / 场景）；序列化字段（public / `[SerializeField]`）不改名不改类型，确需改名加 `[FormerlySerializedAs("旧名")]`。基类里的 Unity 消息方法（`Start` / `Update` / `OnEnable` / `OnTriggerEnter2D` 等）是 `virtual` 的，子类一律写 `protected override`，不要再写同名的私有方法（会静默覆盖基类的那个）。

| 类别 | 基类（文件） | 继承它的类 | 主要扩展点 |
| --- | --- | --- | --- |
| 敌人 | `BasicEnemy`（abstract，`Enemy/BasicEnemy.cs`） | `BasicShooter` → `ChargeShooter`（abstract，`Enemy/ChargeShooter.cs`）→ `EnemyBallShooter`、`EnemyPrism` → `EnemySpread` / `EnemyLaser` / `EnemyEraser` / `EnemyInkShield`；`EnemyDog`；`EnemyBookKnight`、`EnemyInkBlot`、`EnemyThumbtackMiner`；`Batch3Enemy`（abstract）→ `EnemyWhiteOut` / `EnemyCalculator` / `EnemyGlueStick` / `EnemyTapeRacer` / `EnemyMultipleChoice` | `Move()`、`Update()`、`Start()`、`OnTriggerEnter2D`（子类自己写）；工具：`Hurt` / `HurtFrom` / `HurtByAlly`、`Die(killed)`、`GiveMoney`、`FacingTarget`、`Rotate`、`CheckRange`。`BasicShooter`：`Shoot()`、`SpawnBullet()`；`ChargeShooter`：蓄力动画 + 动画事件开火；`Batch3Enemy`：`Tick(dt)`（必须）、`PickWanderPoint`、`CurrentWanderSpeed`、`OnMoved`、`UpdateVisual`、`FireStraight` |
| Boss | `PageBoss`（abstract，`Boss/PageBoss.cs`） | `EraserKing`、`Inkling`、`PencilCarrier`、`RedPenGrader` | 必须：`DisplayName`、`Damage()`、`Die()`；受伤：`OnBodyDamaged`、`AcceptBodyHit`、`BodyHittable`、`OnTriggerEnter2D`（默认子弹 → `BossDamage.HitByBullet`）；画圈：`OverlapsLoop`、`AimTransform`；弱点流程：`CanLeavePage`、`AllowForcedExpose`、`WeakPointLookFor`、`OnLeavingPage`、`OnReturnedToPage`、`SelfHitStunFor`、`OnSelfHitStunStart`；移动轮换：`MoveModeWeights`、`MoveModeName`、`OnMoveModeChanged` + `TickMoveMode`；工具：`InitBodyHealth`、`FinishDefeat`、`AddMoney`、`SpawnSmokeBurst`、`RequestWeakPointExpose` |
| 模组 | `RunMod`（纯 C#，`Run/RunMod.cs`）+ `RunModEffect`（abstract MonoBehaviour，`Run/RunModEffect.cs`） | `RunMod`：普通模组、兜底卡、笔卡直接 new；`RunSuperMods.SuperRunMod`（超级模组）。`RunModEffect`：`ThemeMods`、`SuperModRunner` | `RunMod`：构造时给 `apply` 委托，或子类覆写 `OnApply(stats)`、`IsAvailable(stats)`；`RunMod.Find` / `RunMod.DrawFrom` 给模组库共用。`RunModEffect`：`Awake()`（先 `base.Awake()`）、`Stats`、`run` |
| 技能 | `SkillBase`（abstract，`Skill/SkillBase.cs`） | `SkillBait`、`SkillShield`、`SkillInvensible` | `TryActivate()`（必须，放出了返回 true）、`InitStats(settings)`（必须，冷却 "cooling" 基类已读）、`Start()`；冷却计时、遮罩、`Enable` / `Available` / `Init` 在基类 |
| 飞船 | `PlayerController`（abstract，`Player/PlayerController.cs`） | `Rocket`、`Plane`、`UFO` | `Turning()`（贴图朝向，UFO 覆写成左右倾斜）；移动、胶水、登记 TargetService 在基类 |

**新增一个敌人**
1. 选父类：会开枪的继承 `BasicShooter`（有蓄力动画、在动画事件里开火的继承 `ChargeShooter`，或直接继承 `EnemyPrism` 复用三棱镜的预制体和动画，覆写 `ShootPrism`）；在场上游走、写攻击逻辑的继承 `Batch3Enemy`（只需实现 `Tick`）；完全自定义的继承 `BasicEnemy`，覆写 `Update` / `Move`，自己写 `OnTriggerEnter2D`（先 `CombatRules.IgnoreHitOn`，扣血 `HurtFrom`，给钱 `GiveMoney`）。
2. 有预制体的：放 `Assets/Prefabs/Enemy/`，加进 Main 场景 `GameController.enemyList`。没有预制体的：仿照 `Batch2Enemies` / `Batch3Enemies` / `Page4Enemies` 用代码生成模板，经 `ExtraEnemyRoster.Merge` 追加。
3. 在 `Spawn/SpawnSettings.DefaultRules` 加一行刷怪规则（解锁时间、权重；查不到规则时默认权重 1.5）。
4. 图鉴：`Core/CodexData.cs` 的名字列表、`Menu/CodexIcons.cs` 的图标，`Core/LocTable.cs` 填中英文。
5. 需要的话在 `DebugTools/AcceptanceScenarios.cs` 加一个自动验收场景。

**新增一个 Boss**
1. 新建 `XxxBoss : PageBoss`：实现 `DisplayName`、`Damage()`、`Die()`（`if (IsDead) return; IsDead = true;` 取消攻击，然后 `FinishDefeat(smoke, 圈数, 半径, moneyOnDefeat)`），`Awake` 里 `InitBodyHealth(血量)`。
2. 写一个 `public static PageBoss Spawn(BossSpawnContext ctx)` 用代码创建物体并挂上组件（参考 `PencilCarrier.Spawn`），在 `BossRegistry` 的静态构造里 `Register("XxxBoss", XxxBoss.Spawn)`。
3. 在 `PageConfig.CreateDefaults` 里把某页的 `bossId` 改成它（或像红笔一样加开关）。
4. `Update` 里 `WeakPointBusy` 时暂停攻击 / 移动；按需覆写受伤、弱点流程、移动轮换的扩展点；部位实现 `IBossTarget`，受伤后调 `ReportPartDamage`。
5. 本地化名字、图鉴、`AcceptanceScenarios` 的 Boss 场景照已有 Boss 补齐。

**新增一个模组**
1. 在 `RunModLibrary` 加 id 常量，`Build()` 里 `new RunMod(id, 英文名, 英文描述, T(标签), T(前置) 或 null, 叠加上限, s => 改 RunStats)`；需要新的倍率 / 开关时加到 `RunStats`。
2. `LocTable` 填 `mod.<id>.name` / `mod.<id>.desc`（中英文），`CodexIcons` 给涂鸦（EditMode 测试 `CodexIcons_EveryModHasDoodle` 会检查）。
3. 效果只是改数值的到此为止。需要每帧逻辑 / 订阅事件的：写一个 `RunModEffect` 子类读 `Stats` 的开关，在 `RunManager.Awake` 里 `AddComponent`（参考 `ThemeMods`）。
4. 一类模组有共同的选中逻辑时，继承 `RunMod` 覆写 `OnApply`（参考 `RunSuperMods.SuperRunMod`）。

**新增一个技能**
1. 新建 `SkillXxx : SkillBase`，实现 `TryActivate()` 和 `InitStats(settings)`。
2. 在 Main 场景技能栏复制一个技能图标物体，挂上新组件、设好 `coolingMask`，加进 `SkillManager.skillList`（name 与存档一致）。
3. `SaveSystem` 默认存档里加技能（价格、`SkillStat`），旧存档迁移会补上；菜单技能商店（`Props`）加对应 UI。`LocTable` 填名字。

**新增一种飞船**
1. 新建 `Xxx : PlayerController`（文件名 = 类名），需要不同的朝向表现时覆写 `Turning()`。
2. 复制一个飞船预制体，换上新组件和贴图（设好 `playerSprite`、`smoke`）。
3. `SaveSystem` 默认存档加飞船，`ShipSaveData` 加墨水默认值，菜单 `Ships.shipPrefabs` 加属性卡，Main 场景 `GameController.shipPrefabs` 加预制体（按飞船名生成）；自带特性在 `RunLoadout` 里按飞船名处理（参考 UFO）。`LocTable` 填 `ship.<名字>.name`。

## 4. 待办与已知问题

第一批任务（存档、Dog、局内成长、老师巡视、性能地基、纸页 + Eraser King、菜单墨水升级、第二批模组）已在 12 月 3 日全部合并到 `main`。

第二批 9 个任务（修菜单购买、三个装备槽 + 三支新笔、新敌人墨渍 / 课本骑士 / 图钉怪、墨水瓶 Boss、第三批模组、课间选路 + 按页加血 + 精英词缀、每局记录 + 调参面板、纸面与翻页、铅笔母舰）也已合并到 `main`。第 1 次试玩（`main @ b401b64`）的反馈和设计方案见 `PLAYTEST.md`。

**12 月 5 日任务 T1–T18 已合入本地分支 `integration/1205`，待 Lin 审阅后合入 `main`：**

| 任务 | 分支 | 内容 | 验收 |
|---|---|---|---|
| T1 | `task/boss-damage-model` | Boss 伤害模型：本体 / 部位分开计血，各伤害来源统一结算 | ACCEPTANCE 第 20 节 |
| T6 | `task/small-fixes` | 暂停退出存金币；模组拿满后的兜底卡 | 第 21 节 |
| T3 | `task/standard-font-l10n` | 标准字体（LegacyRuntime）+ 中英文本地化，默认中文 | 第 22 节 |
| T5 | `task/teacher-strike` | 被老师抓到：扔粉笔擦（范围攻击） | 第 23 节 |
| T4 | `task/enemy-dropin` | 敌人从上方降落（阴影预警） | 第 24 节 |
| T2 | `task/boss-weakpoint` | Boss 弱点：离场、圈弱点、回场 | 第 25 节 |
| T7 | `task/code-review-sweep` | 代码审查修 bug（15 个） | 第 26 节 |
| T9 | `task/review-followups` | 待定点处理（Lin 12-05 决定）：Boss 出场前老师不巡视、关窗结算金币、图钉怪子弹修复 | 第 27 节 |
| T10 | `task/ally-expansion` | 敌人倒戈扩充：每种敌人的倒戈行为、统一标记、上限 4、结束时墨水爆开、3 张倒戈模组、倒戈统计 | 第 28 节 |
| T11 | `task/settings-menu` | 设置菜单（主菜单 + 暂停菜单）：主音量、震屏强度、全屏、语言，存进存档 | 第 29 节 |
| T12 | `task/tutorial-hints` | 新手引导：第 1 页逐步便利贴提示 + 弱点 / 倒戈情境提示，设置里可重置 | 第 30 节 |
| T13 | `task/enemies-batch3` | 第三批敌人：修正液怪、计算器怪、胶水怪（第 2 页起），含倒戈行为 | 第 31 节 |
| T14 | `task/codex` | 涂鸦图鉴：敌人 / 模组 / 装备，遇到才解锁，敌人有累计击杀和倒戈次数 | 第 32 节 |
| T15 | `task/code-review-sweep-2` | 第二轮代码审查（T9–T14）修 bug（6 个）：胶水离开瞬移、同帧倒戈互炸给金币、分叉复制体慢弹变快、墨渍碎片重复计倒戈、复制体带倒戈色、情境提示没显示就记看过 | 第 33 节 |
| T16 | `task/audio` | 音效系统 + 程序合成占位音效（18 个）+ 课堂环境底噪；设置里加音乐 / 音效音量 | 第 34 节 |
| T17 | `task/hit-feedback` | 涂鸦风打击反馈：击中描边 + 星形、击杀碎屑 + 顿帧、反弹 V 墨点、画圈加粗、受伤红色暗角 + 飞船闪、连击计数 | 第 35 节 |
| T18 | `task/code-review-sweep-3` | 第三轮代码审查（T16、T17）修 bug（7 个）：连续顿帧拖慢游戏、暗角贴图泄漏、反馈贴图查找产生垃圾、暗角 / 连击字在暂停时定住、选卡中暂停菜单无按钮声、暂停中攒下音效、描边偏移 / 画在隐藏精灵上 | 第 36 节 |
| T19 | `task/debug-panel` | 运行时调试面板（`` ` `` / F12）：模组、敌人生成 / 倒戈、Boss 部位和弱点、老师 / 升级 / 课间 / 翻页 / 速度 / 单步、无敌 / 金币 / 墨水、状态信息 | 第 37 节 |
| T20 | `task/playtest-fixes-1` | 试玩反馈：射手（课本骑士等）不再被自己的子弹打到；暂停菜单里的设置面板排序层修正、按画布大小缩放 | 第 38 节 |
| T21 | `task/dropin-fade` | 敌人入场改为原地由大变小 + 淡入（`dropIn.style`，可切回从上方落下），淡阴影可关 | 第 39 节 |
| T22 | `task/boss-tuning-1` | Boss 调整：墨水瓶断触手后攻击升级、只有断触手才露出弱点；铅笔母舰弹速 20 → 10 + 开火预警；橡皮王受 8 次攻击后冲刺；Boss 子弹不伤自己 | 第 40 节 |
| T23 | `task/smoke-tests` | 自动冒烟测试：PlayMode 5 个 + EditMode 3 个，测试数据隔离；修 Build Settings 缺 Main、调试面板无敌无效 | 第 41 节 |
| T24 | `task/codex-art` | 图鉴模组 / 装备改成代码画的黑线涂鸦图标（37 个）；中文文案润色 | 第 42 节 |
| T25 | `task/design-page4` | 第 4 页 + 新 Boss 设计稿 `DESIGN-page4.md`（只有文档，等 Lin 选方案） | — |
| T26 | `task/code-review-sweep-4` | 第四轮代码审查（T19–T24）：修 1 个（橡皮王离场预警期间攒冲刺次数、回场就冲刺），4 个待定点；PLAYTEST 第 4 次脚本补 T23–T24 | 第 43 节 |
| T27 | `task/acceptance-tests` | 自动验收测试：PlayMode +11、EditMode +1（共 PlayMode 16、EditMode 5），ACCEPTANCE 第 20–43 节 40 条标〔自动〕，PLAYTEST 末尾人工验收精简清单（36 条） | ACCEPTANCE 开头的提示 |
| T28 | `task/perf-stress` | 性能压力测试（300+ 子弹、30+ 敌人、60 秒，Explicit 不进 Run All）+ 3 个安全优化（CompareTag、TryGetComponent、胶水痕包围盒）：每帧 GC 42.5 → 17.5 KB；报告在仓库外 `_reports/perf-T28.md` | 不需要人工验收（冒烟测试全过） |
| T29 | `task/boss-redpen` | 第 4 页 Boss 红笔阅卷老师，`Page4Options.RedPenBoss`（12-11 起默认开，`task/page4-defaults`） | 第 5 次试玩脚本 |
| T30 | `task/enemies-page4` | 第 4 页敌人：涂改带小车、选择题方框（`Enemy/Page4/`），`Page4Options.Enemies`（12-11 起默认开，`task/page4-defaults`） | 第 5 次试玩脚本 |
| T31 | `task/perf-followup` | 偶发卡顿帧定位并修好，打击反馈特效上限 300；报告在仓库外 `_reports/perf-T31.md` | 不需要人工验收 |
| T32 | `task/code-review-sweep-5` | 检查 T29–T31，修 2 处：倒戈敌人一次冲刺撞红笔可能算两次；翻页 / 课间时假子弹和涂改带没清掉。新增设计点 79–86 | PLAYTEST "第 5 次试玩脚本" |
| T33 | `task/boss-selfhit-stun` | 铅笔母舰 / 红笔老师被自己反射回来的激光 / 叉打中：激光照常播完，先晕 2.5 秒（星星 + 横幅）再离场；调试面板 "Self-hit stun" | 第 44 节，自动 S44_SelfHitStun |
| T34 | `task/loadout-menu-only` | 局内只选笔：去掉 Tool / Hull 槽；技能用菜单的，UFO 飞机自带受击判定 ×0.6（菜单面板有说明）；结算"笔 / 技能 / 飞机" | 第 45 节，自动 S45_LoadoutPenOnly |
| T35 | `task/spicy-strip-pen` | 新笔辣条：不反弹，画圈圈住的敌人不受伤、倒戈；删 Graffiti Turn，倒戈模组改要辣条；Red Ink 改名加辣 | 第 46 节，自动 S46_SpicyStrip |
| T36 | `task/code-review-sweep-6` | 检查 T33–T35，修 1 处：调试面板移除模组时笔退回铅笔（F5 切的辣条丢失）。新增设计点 94–95 | PLAYTEST "第 6 次试玩脚本" |
| T37 | `task/spawn-margin` | 敌人出生点离可玩区域边缘至少 1.2（`DropInSettings.spawnEdgeMargin`），刷怪 / Boss 召唤 / 调试随机落点都走它；Batch3 敌人和图钉怪游走边距 0.4 / 0.3 → 0.8 | 第 47 节，自动 S47_SpawnMargin |
| T38 | `task/boss-movement-variety` | 四个 Boss 各加 2 种移动方式并轮换（橡皮王斜线穿行 / 追行，铅笔下压 / 变速，墨水瓶漂移 / 换位，红笔弧线 / 停顿换位）；攻击、血量、弱点规则不变 | 第 48 节，自动 S48_BossMoveVariety |
| T39 | `task/code-review-sweep-7` | 检查 T37–T38，修 3 处：S47 永远找不到降落中的敌人（必定失败）、S48 轮换间隔设晚了可能误报、铅笔进第二阶段时还挂着下压方式；第 6 次试玩脚本补 T37–T38 看点和设计点 55–61 | PLAYTEST "第 6 次试玩脚本" D、E 节 |
| 12-11 | `task/page4-defaults`、`task/ally-coins`、`task/ally-cap-replace` | 试玩决定：第 4 页默认红笔老师 + 两种新敌人（37）；倒戈敌人爆开时给一次金币（48）；名额满挤掉最早倒戈的（54）。57、58 待试玩，没改 | 第 49 节，PLAYTEST "第 7 次试玩脚本" |

以上全部只做过编译检查，还没在 Unity 里跑过。试玩路线见 `PLAYTEST.md` 的"第 2 次试玩脚本"（T1–T7）和"第 3 次试玩脚本"（T9–T18，末尾有合并验收时待 Lin 决定的设计点）。

已知问题和风险：
- **弱点伤害可能过高**：默认 `weakPointDamageFraction` 0.25，墨水瓶 4 条触手、铅笔母舰 4 个炮台各露出一次弱点，全部圈中就是 100% 本体血量，可能在第一阶段就打死 Boss（第二阶段打不到）。建议试玩后把部位露出的弱点伤害降到约 0.15，或每个 Boss 单独设。
- **本体伤害倍率**：`bodyDamageMultiplier` 0.1 暂时保留；如果橡皮大王很少露出弱点（反弹打背面、撞墙不好触发），可以单独调到 0.15–0.2。
- **弱点每次露出只能攻击一次**（Lin 已确认）：圈中或机会用掉（圈空 / 超时）后弱点立即无敌，马上进入收回 + Boss 回场的表演，不等剩余倒计时。现有流程已经是这样（T9 核对，未改代码）。
- **离场期间任何画圈都算用掉弱点机会**（包括在别处画圈清子弹）：Lin 已确认保持现状。
- **中文字体**：`LegacyRuntime.ttf` 本身没有中文字形，中文靠操作系统的字体回退。Windows / macOS 一般正常；如果某台机器上中文显示成方块，需要导入一个带中文的开源字体并设为 `UIFont.Default`。
- **Boss 出场前和 Boss 战期间老师不巡视**（T9）：普通阶段剩余不到 `PageDirector.teacherQuietBeforeBoss`（默认 8 秒）时、以及清场阶段开始时挂起 TeacherPatrol，挂起时取消已排队、未落地的粉笔擦；翻页后恢复。所以正常流程里板擦打 Boss 的伤害（`bossDamage`）只有 F8 调试时才会出现。
- **倒戈数值全部未试玩**（T10）：爆开伤害 2 / 半径 1.3、骑士挡 6 发、上限 4 都是估的；倒戈敌人现在结束时消失而不是变回敌人，经济（12-11 起爆开时补一次金币）和节奏要试玩确认。待 Lin 定的点见 ACCEPTANCE "设计上可能不同" 第 39–43 条。
- 一局中途直接关窗（Alt+F4）现在也会结算本局金币（T9，`GameController.OnApplicationQuit`）。
- 菜单购买飞船和技能没反应的问题已在 `task/fix-menu-buy`（12 月 3 日合并）修复，第 1 次试玩没有再报告；第 2 次试玩顺带确认。
- `HealthManager.Damage` 不检查无敌，外部伤害请走 `PlayerCollider.TakeHit`。
- **死亡帧内的敌人**：`BasicEnemy.Die` 只标记、`Destroy` 到帧末，这一帧里敌人仍在 TargetService 列表中。新写"对周围敌人生效"的代码请跳过 `IsDead`（T15 加的）。
- **复制运行中的物体**（`Instantiate` 分裂、分身）：非序列化字段（阵营、`speedScale`、反弹标记）和被倒戈染过的颜色都要手动处理，见 `RunManager` 分叉、`EnemyInkBlot.Split`、`EnemyPageScaling.SpawnLayeredSplits`。
- **顿帧会稍微拉长各种游戏时间计时**（老师、弱点、教程、技能冷却）：每次约 0.03 秒，且两次至少隔 0.15 秒，影响可以忽略；如果以后有"精确到帧"的计时，请用 unscaled 时间或在顿帧时跳过（`HitFeedback.IsHitStopping`）。
- **T26 审查（T19–T24）**：确认调试面板不打开时不影响正常游戏（不在 Development Build 里不生成；速度 1x 时不改 timeScale；跳过课间的标记只由调试翻页设置、下一次翻页就清掉）；敌人不走对象池，入场淡入的颜色在 Destroy 前恢复；子弹回池时清掉 `Shooter`。修了橡皮王冲刺计数的一个问题，另有 4 个待定点（ACCEPTANCE 设计点 75–78）。
- **冒烟测试的边界**：测试只证明"流程走得通、不报错、timeScale 能恢复"，不检查手感、数值和画面；测试用 3 倍速和反射调用直接触发弱点 / 部位，所以不覆盖"玩家真的画圈圈中"的判定。
- **T15 审查留下的可疑点（未改）**：墨渍图鉴击杀按碎片累计；修正液里按住左键墨水照常回复；倒戈墨渍的小墨渍不受倒戈上限限制。都写进了 ACCEPTANCE "设计上可能不同" 第 54–56 条。

## 5. 给 agent 的工作约定

1. 先读本文件。
2. 在独立的 git worktree 和分支上工作（分支名见任务），基于 `main` 最新提交。**不要切换或改动主工作区的分支**：Unity 编辑器一直开着主项目。
3. 不能启动 Unity，只能改文件。编译检查：建一个临时的 SDK 风格 csproj（`netstandard2.1`），引用 `C:/Program Files/Unity/Hub/Editor/6000.3.6f1/Editor/Data/Managed/UnityEngine/*.dll`，再加上项目 `Library/ScriptAssemblies` 里的 `Cinemachine.dll` 和 `UnityEngine.UI.dll`，然后 `dotnet build`。**提交前必须编译通过**。临时 csproj 不要提交。编辑器脚本（`Editor/` 目录、`UnityEditor`）需要另外引用 `UnityEditor*.dll`。
4. 尽量不手改场景和预制体 YAML。需要新对象时，用 `[RuntimeInitializeOnLoadMethod]` 或代码动态创建。确实要改预制体时，在汇报里说明原因。新文件要配 `.meta`，GUID 用随机生成的 32 位十六进制。
5. 存档结构的改动必须兼容旧存档。
6. 只改任务范围内的文件；需要动范围外的文件时，做最小改动并在汇报里列出。不要做任务以外的重构。
7. 玩家可见文字一律走本地化表，中文和英文都要填（`Core/LocTable.cs`，界面用 `Loc.Get` / `Loc.Format`）；日志、调参面板可以只用英文；代码注释用中文。
8. 所有可调参数用 `[SerializeField]` 或 public 字段，并给默认值。
9. 提交信息用中文，可以分多次提交；不要推送，不要合并到 main。
10. 新的子弹和特效走 `ObjectPool`，查找目标走 `TargetService`，击杀、升级等事件走 `CombatEvents`。
11. 完成后汇报：①改动和新增的文件，以及原因 ②可调参数和默认值 ③需要在 Unity 里手动做的事 ④试玩检查清单（逐条可验证）⑤已知问题和风险 ⑥可能和其他分支冲突的文件。
