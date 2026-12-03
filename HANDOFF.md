# HANDOFF — Doodle Spaceship

给接手的人和 agent 的交接文档。开工前先读完这一份。

## 1. 项目基本情况

- Unity 6000.3.6f1，2D，内置渲染管线。场景：`Menu`（build index 0）、`Main`（战斗，index 1）。`Menu 1.unity` 是旧场景，不在流程里。
- 主题：学生上课走神在纸上涂鸦。玩家**没有武器**，靠诱导敌方子弹误伤敌人，再用"墨线"作战：
  - 按住**右键**画线；墨线反弹子弹，反弹后的子弹直线飞行、不再追踪。
  - 画出闭合圈：清掉圈内敌方子弹，对圈内敌人造成伤害，并返还部分墨水。
  - 墨线消耗墨水，墨水随时间恢复；每笔有留存时间，到时淡出。
- 飞船实时跟随鼠标。左键释放当前技能（Bait 诱饵 / Shield 护盾 / Invensible 无敌）。
- 字体 `MEllybO0_fONt` 只有 ASCII 字符，所以**游戏内文字一律用英文**。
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
| **Dog 要还原** | 基线提交 `86cb794` 删掉了 Dog，现在决定还原（任务 2） |
| **第 1 页 Boss** | 橡皮怪 Eraser 的放大版 **"Eraser King"**（任务 6） |
| **只用英文** | 游戏内文字暂时只用英文；代码注释用中文 |
| **技能不再扣金币** | 技能释放只看冷却；技能的购买（解锁）价格不变（任务 1 落实） |

## 3. 当前系统一览

### 墨线 `Assets/Scripts/Ink/`
- `InkSystem`：单例 `InkSystem.Instance`，进入场景时用 `[RuntimeInitializeOnLoadMethod]` 自动创建（场景里已有就不重复创建）。
  - **F1** 开关墨线（`inkEnabled` / `SetEnabled(bool)`）。
  - 公开属性和方法：`Ink`、`IsDrawing`（当前正在画一笔）、`WaitingForRelease`、`LineMaterial`、`InkMaterial`、`SetInkStats(...)`、`RaycastInk(origin, dir, maxDist, out hitDist, out normal)`。
  - 可调参数：`maxInk` 12、`inkRegenPerSecond` 4、`strokeLifetime` 4、`lineWidth` 0.08、`loopDamage` 2、`autoCloseDistance` 1.2、`enemyLoopMargin` 0.5、`loopInkRefundRatio` 0.5、`loopInkRefundPerEnemy` 2 等。
  - 画圈结算时用 `FindObjectsByType` 找到所有 `BasicBullet` 和 `BasicEnemy`，对圈内敌人调用 `Hurt(loopDamage)`。
- `InkStroke`：单笔墨线，负责碰撞和反射（`TryReflect`，拐角处混合法线）。
- `InkGeometry`：几何工具（耳切三角化、多边形中心等）。
- `InkHud`：运行时创建的 uGUI 墨水条（Screen Space Overlay，参考分辨率 1920×1080）。
- `InkTexture`、`InkLoopEffect`、`InkCameraShake`：笔迹纹理、画圈特效、不依赖 Cinemachine 的震屏。

### 敌人 `Assets/Scripts/Enemy/`
- 接口（定义在 `BasicEnemy.cs`）：`Damage`、`Enemy.SetPosition`、`Enity.Hurt`、`Sensor.Activate`。
- `BasicEnemy`：飞到 `endPosition` 就位，之后朝向 Bait 或玩家。**死亡的统一入口是 `BasicEnemy.Die()`**（protected，生成烟雾并销毁自身），血量走 `Hurt(int)`。
- 子类：`BasicShooter` → `EnemyBallShooter`、`EnemyPrism`、`EnemySpread`；另有 `EnemyLaser`（可被墨线反射）、`EnemyEraser`（橡皮怪：贴线擦掉整笔）、`EnemyInkShield`（墨盾怪：只吃反弹子弹、画圈和激光）。
- `SensorCollider.cs` 仍然存在（原本给 Dog 用）。
- 预制体：`Assets/Prefabs/Enemy/` 下有 BallShooter、Prism、SpreadShooter、LaserShooter、Eraser、InkShield（以及测试用的 TestShooter）。

### 子弹 `Assets/Scripts/Bullet/`
- `BasicBullet`：追踪 Bait 或玩家，`lifeTimer` 到期后直线飞。离开发射者的碰撞体后才激活（tag 变成 `Bullet`），之后碰到 Enemy、Player 或 Bait 就销毁，敌人在自己的碰撞回调里扣血（友伤）。
  - 墨线钩子：`Reflect(normal, lockTime)`、`IsReflected`、`IsReflectLocked()`；`Die()` 是 public。
- `BallBullet`、`PrismBullet`。

### 刷怪 `Assets/Scripts/Spawn/`
- `SpawnDirector`（纯 C#）+ `SpawnSettings`（在 GameController Inspector 里调）。按**预制体名称**匹配规则。
- 默认解锁表：BallShooter 0s/权重 3 → Prism 40s/3 → SpreadShooter 90s/2 → LaserShooter 150s/1.5。表外的敌人（Eraser、InkShield 等）用默认值 120s / 1.5。
- `GameController` 持有 `enemyList`，新敌人追加到列表末尾。

### 玩家 `Assets/Scripts/Player/`
- `PlayerController`（Rocket / Plane / UFO 子类）、`PlayerCollider`（受击 + 无敌时间 1 秒；**非碰撞伤害走 `PlayerCollider.TakeHit(int)`，会遵守无敌**）、`HealthManager`（生命和护盾 UI；`Damage(int)` 本身不检查无敌）。

### 技能 `Assets/Scripts/Skill/`
- `SkillManager`：左键释放；目前 `gameController.UseSkill(price)` 会扣金币，**这一点要按新决定改掉**（任务 1）。
- `SkillBait` / `Bait`（tag `Bait`，吸引子弹和敌人朝向）、`SkillShield`、`SkillInvensible`。

### 存档
- `Assets/StreamingAssets/data.xml`：金币、当前飞船和技能、各飞船属性等级、技能解锁状态。
- `ShipSaveData`：读取墨水上限和墨水恢复的等级，并在内存中把旧结构（speed/acceleration）迁移成新结构。
- **已知 bug**：`MenuController` 读 StreamingAssets，却写 `Application.dataPath/data.xml`（也就是 `Assets/data.xml`）；`GameController` 读写 StreamingAssets。菜单里买的东西可能到不了战斗里。任务 1 会修。
- `Assets/data.xml`、`Assets/dataClean.xml`：历史遗留（前者由菜单写入，后者是干净模板）。

### 菜单 `Assets/Scripts/Menu/`
- `MenuController`、`Ships` / `AttributeController` / `AttributeUI`（属性星级，`AttributeUI.Upgrade`）、`Props` / `PropController`（技能商店）。

### 快捷键
- `F1` 墨线开关；`Esc` 暂停；右键画线；左键技能。
- 已规划：`F2` 老师巡视开关（任务 4）、`F3` 立即升级（任务 3）、`F4` 跳到 Boss（任务 6）。

## 4. 待办与已知问题

待办（任务编号对应任务单）：
1. 存档系统：统一到 `SaveSystem`，存成 JSON（`persistentDataPath/save.json`），从 XML 迁移；技能不扣金币。分支 `task/save-system`
2. 还原 Dog，接入刷怪和墨线反射。分支 `task/restore-dog`
3. 局内成长 MVP：铅笔屑经验、便利贴三选一、8 个模组。分支 `task/run-progression`
4. 老师巡视。分支 `task/teacher-patrol`
5. 性能地基：TargetService、对象池（第一轮合并后启动）。分支 `task/perf-foundation`
6. 纸页结构 + Eraser King（任务 2 合并后启动）。分支 `task/pages-boss`
7. 菜单购买墨水升级（任务 1 合并后启动）。分支 `task/shop-upgrades`
8. 第二批模组（任务 3、5 合并后启动）。分支 `task/mods-batch2`

已知问题：
- 很多 Update 路径上每帧调用 `GameObject.FindGameObjectWithTag`（`BasicEnemy.Move`、`BasicBullet.Move` 找 Bait 等），任务 5 处理。
- 子弹、烟雾都用 Instantiate/Destroy，没有对象池。
- 敌人死亡没有统一事件；需要时在 `BasicEnemy.Die()` 里做最小改动发事件。
- `HealthManager.Damage` 不检查无敌，外部伤害请走 `PlayerCollider.TakeHit`。
- 运行时会改写 `Assets/StreamingAssets/data.xml` 里的金币，工作区经常出现这个文件的改动：**不要提交它**（任务 1 完成后就不会再写了）。

## 5. 给 agent 的工作约定

1. 先读本文件。
2. 在独立的 git worktree 和分支上工作（分支名见任务），基于 `main` 最新提交。**不要切换或改动主工作区的分支**：Unity 编辑器一直开着主项目。
3. 不能启动 Unity，只能改文件。编译检查：建一个临时的 SDK 风格 csproj（`netstandard2.1`），引用 `C:/Program Files/Unity/Hub/Editor/6000.3.6f1/Editor/Data/Managed/UnityEngine/*.dll`，再加上项目 `Library/ScriptAssemblies` 里的 `Cinemachine.dll` 和 `UnityEngine.UI.dll`，然后 `dotnet build`。**提交前必须编译通过**。临时 csproj 不要提交。编辑器脚本（`Editor/` 目录、`UnityEditor`）需要另外引用 `UnityEditor*.dll`。
4. 尽量不手改场景和预制体 YAML。需要新对象时，用 `[RuntimeInitializeOnLoadMethod]` 或代码动态创建。确实要改预制体时，在汇报里说明原因。新文件要配 `.meta`，GUID 用随机生成的 32 位十六进制。
5. 存档结构的改动必须兼容旧存档。
6. 只改任务范围内的文件；需要动范围外的文件时，做最小改动并在汇报里列出。不要做任务以外的重构。
7. 游戏内文字一律用英文；代码注释用中文。
8. 所有可调参数用 `[SerializeField]` 或 public 字段，并给默认值。
9. 提交信息用中文，可以分多次提交；不要推送，不要合并到 main。
10. 完成后汇报：①改动和新增的文件，以及原因 ②可调参数和默认值 ③需要在 Unity 里手动做的事 ④试玩检查清单（逐条可验证）⑤已知问题和风险 ⑥可能和其他分支冲突的文件。
