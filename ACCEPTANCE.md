# 验收清单（第一批任务 1–8 @ 5c56241，以及之后的收尾改动）

所有改动只做过编译检查，**都还没在 Unity 里跑过**。建议按下面的顺序测：存档 → 菜单 → 战斗基础 → 局内成长 → 巡视 → 页与 Boss → 长时间。

**操作**：左键按住画线 · 右键放技能 · Esc 暂停（12 月 3 日起左右键互换）
**调试键**：F1 墨线开关 · F2 老师巡视开关 · F3 立即升级 · F4 跳到本页 Boss · F9 调参面板
**存档工具**：Tools/Doodle → Open Save Folder / Delete Save / Delete Save And Re-migrate Legacy XML
**每局记录**：Tools/Doodle → Open Run Logs / Summarize Run Logs

---

## 0. 准备
- [ ] 切回 Unity 后编译通过，Console 没有红字
- [ ] 进入 Play 前，Console 也没有缺失脚本或缺失引用的警告（Dog 预制体、`Resources/ExtraEnemies.asset`）

## 1. 存档（任务 1）
- [ ] 首次启动时 Console 出现 "Migrated legacy data.xml"，存档目录里生成 `save.json`
- [ ] 迁移结果符合预期：金币约 2100（两份旧 XML 取较大值），飞船和技能全部解锁，当前技能是 Invensible
- [ ] 执行 Delete Save And Re-migrate Legacy XML 后再启动，会重新迁移
- [ ] 执行 Delete Save 后再启动：0 金币，只解锁 Rocket，没有技能
- [ ] 在菜单里买 Plane 并选中，进战斗后出生的是 Plane
- [ ] 战斗中赚到金币后打完一局，回到菜单金币显示正确，`save.json` 里的数字也一致
- [ ] 战斗中放技能不扣金币，只受冷却限制
- [ ] 玩过之后 `Assets/StreamingAssets/data.xml` 不再被改写

## 2. 菜单购买升级（任务 7）
- [ ] Ink 和 Ink Regen 两行星级右侧有 "+价格" 按钮，不挡住星星、文字和 Select/Buy 按钮；Health 和 Shield 两行没有按钮
- [ ] 切到 6 星飞船（Plane、UFO），按钮不超出面板或屏幕，也不和 Next 箭头重叠 ⚠️ 这项最可能需要微调
- [ ] 未解锁的飞船不显示按钮；买下飞船后按钮立即出现
- [ ] 点 "+" 后：多亮一颗星，金币减少，按钮价格变成下一级（100 → 150 → …）
- [ ] 满级时按钮显示 "MAX"、置灰、点不动；金币不够时置灰，金币变化后状态自动刷新
- [ ] 重新进 Play 后，升级等级仍然保留（`save.json` 里的 `ink.level` / `inkRegen.level`）
- [ ] Rocket 的 Ink 升 1 级后进战斗，墨水上限 +1.5；Ink Regen 升 1 级后，恢复速度每秒 +0.5

## 3. 战斗基础与性能（任务 5）
- [ ] BallShooter 和 Prism 的子弹会追踪玩家；放出诱饵后，子弹、敌人和激光都转向诱饵，诱饵消失后转回玩家
- [ ] SpreadShooter 的三发扇形角度正确，连续多轮（子弹复用之后）也不会叠成一发
- [ ] 子弹不会打到发射它的敌人，飞离发射者后才能伤到敌人
- [ ] 墨线反弹后的子弹直线飞行，误伤敌人照常扣血、加金币
- [ ] 画圈能清掉圈内子弹（冒小烟）并伤害圈内敌人
- [ ] 敌人、诱饵、玩家死亡时都会冒烟，烟雾播完后消失
- [ ] 玩家死亡后 Console 没有报错；Restart 和回菜单再进战斗都正常

## 4. Dog（任务 2）
- [ ] 开局约 70 秒时出现第一只 Dog，之后按权重混在普通刷怪里
- [ ] Dog 大小和其他敌人一致，动画正常
- [ ] 飞船靠近到约 3 单位：Dog 播放攻击动画，蓄力约 0.5 秒后直线冲刺；有诱饵时优先冲诱饵
- [ ] Dog 冲刺撞到其他敌人：1 血的敌人死亡，Dog 自己也死，并加金币
- [ ] 在 Dog 冲刺路线上斜着画一条墨线：Dog 镜面反射，可以被引去撞敌群
- [ ] 画平行线、折线或拐角：Dog 不会卡在线上抖动
- [ ] 按 F1 关掉墨线后，Dog 直接穿过原来画线的位置，不报错

## 5. 局内成长：第一批模组（任务 3）
- [ ] 击杀敌人（误伤、反弹、画圈都算）会掉灰色铅笔屑；飞船靠近约 2 单位时被吸过来，顶部经验条增长
- [ ] 敌人飞出边界、玩家死亡后的清场，都**不**掉铅笔屑
- [ ] 经验条满时暂停，弹出 "LEVEL UP!" 和 3 张黄色便利贴
- [ ] 选卡期间按住左键不会画线，右键不会触发技能
- [ ] 选卡期间按 Esc：卡片隐藏，暂停菜单可用；再按 Esc，卡片回来，游戏仍然暂停
- [ ] 点卡片或按 1/2/3 都能拿到模组，之后时间恢复
- [ ] 连按三次 F3：显示 "(+2 more)"，三组卡片依次弹出，全部选完才恢复时间
- [ ] 前置关系生效：Thick Marker → Speed Strip → Split Nib；Loop Practice → Blackout
- [ ] 同一组 3 张卡不重复；单层模组拿过后不再出现；Paper Armor 最多 3 层
- [ ] Long Refill：墨水上限变长
- [ ] Quick-Dry Ink：墨线多留存约 2 秒
- [ ] Thick Marker：墨线变粗，更容易反弹子弹
- [ ] Speed Strip：反弹后的子弹明显变快，伤害 +1
- [ ] Split Nib：第一次反弹时分裂成 2 颗（夹角约 18°），分裂出的子弹不会再分裂
- [ ] Loop Practice：画圈后返还的墨水更多
- [ ] Blackout：画圈伤害 2 → 3
- [ ] Paper Armor：多一个生命格并回 1 血；有护盾时护盾格排在后面
- [ ] 拿了 Speed Strip 之后，敌人**新射出**的子弹仍是原来的速度和伤害（检查对象池有没有重置）
- [ ] 关掉墨线（F1）后升级、选墨线类模组，再打开 F1：不报错，新数值生效
- [ ] 结算面板显示 "LEVEL n   MODS: ..."
- [ ] Restart 后等级回到 1，模组清空

## 6. 局内成长：第二批模组和倒戈（任务 8）
- [ ] 前置关系生效：Loop Practice → Graffiti Turn → Red Ink / Whole Class → Yearbook（接在 Whole Class 后）；Heavy Ink → Bleed Through；Paper Armor → Double Tape
- [ ] Graffiti Turn：圈住 2 血以上的敌人（比如 InkShield），没被圈死的敌人变红，转去打最近的敌人；6 秒后恢复（最后 1 秒闪烁）
- [ ] 同时最多倒戈 2 个，离圈中心近的优先；已经倒戈的敌人再被圈住只会刷新计时，不扣血
- [ ] 倒戈敌人的身体和子弹都不伤玩家和诱饵
- [ ] 倒戈敌人的子弹打原阵营敌人会扣血、加金币、掉铅笔屑；原阵营的子弹也会伤到倒戈敌人
- [ ] 场上只剩倒戈敌人时，它们不开火
- [ ] 倒戈结束后，它之后射出的子弹恢复正常，会追玩家
- [ ] Red Ink：倒戈敌人的子弹会拐弯追踪敌人
- [ ] Whole Class：倒戈持续约 9 秒，最多同时 4 个
- [ ] Yearbook：倒戈敌人死亡时，铅笔屑经验是平时的 2 倍
- [ ] Heavy Ink：BallShooter 的子弹误伤 2 血敌人能一发打死；玩家被普通子弹打中仍然只扣 1
- [ ] Bleed Through：一颗子弹能连穿两个敌人；没被反弹过的子弹仍会被墨盾挡住
- [ ] Graze Refill：子弹贴身擦过会回少量墨水，每秒最多 3 点；同一颗子弹只回一次；反弹子弹和倒戈子弹擦过不回墨
- [ ] Double Tape：升到 5、10、15… 级时回 1 血
- [ ] 叠加：Speed Strip + Heavy Ink 的反弹子弹打普通敌人伤害为 3，打墨盾怪为 6
- [ ] 叠加：Split Nib + Bleed Through，分裂出的两颗子弹都能再穿透 1 个敌人
- [ ] 叠加：倒戈子弹被墨线反弹或分裂后，仍然不伤玩家
- [ ] 倒戈的激光怪不伤玩家，倒戈的橡皮怪不擦墨线，倒戈的 Dog 撞玩家不扣血

## 7. 老师巡视（任务 4）
- [ ] 开局 30 秒内不会出现，之后每 25–45 秒一次
- [ ] 预警阶段：屏幕一侧出现阴影并慢慢变深，"TEACHER IS COMING" 持续约 2 秒，来得及反应
- [ ] "LOOKING..." 期间保持不动、不画线：不会被抓，显示 "PHEW..."
- [ ] 注视期间明显移动，或按左键画线：被抓，扣 1 血，显示红色 "CAUGHT!"，每次巡视只扣一次
- [ ] 被抓时如果还在受击无敌中：只显示提示，不扣血
- [ ] 巡视期间敌人照常移动和开火
- [ ] 按 Esc 暂停时，巡视计时也会停
- [ ] 按 F2：右下角显示 "TEACHER OFF"，正在进行的巡视立刻结束；再按 F2 打开，要等一个完整的间隔才会再来
- [ ] 鼠标正常微动时不会被误判 ⚠️ 如果太敏感，调高 `moveThresholdPerSecond`

## 8. 纸页与 Boss（任务 6）
- [ ] 开局显示 "PAGE 1" 横幅；HUD 显示 "PAGE 1 | 2:30" 并倒计时
- [ ] 倒计时归零后停止刷怪，显示 "BOSS INCOMING"；场上清空后立即出 Boss，否则 10 秒后强制清场
- [ ] Eraser King 约是普通橡皮怪的 3 倍大；顶部显示名字和血条；Boss 战期间不出现老师巡视
- [ ] Boss 沿上、中、下三行来回移动，背后有红色弧线标记
- [ ] Boss 碰到墨线会整笔擦掉，也会擦掉正面扫过的子弹
- [ ] 子弹从正面打中 Boss：不掉血，子弹被弹开，正面闪蓝
- [ ] 子弹从背面打中 Boss：闪红并掉血（召唤物的子弹，或用墨线反弹过去的子弹都行）
- [ ] 把 Boss 圈住不会掉血，但圈内的子弹会清掉，圈内的召唤物会受伤
- [ ] Boss 每 6 秒召唤 2 只 BallShooter，召唤物最多同时 6 只
- [ ] Boss 血量低于一半：血条变橙，名字后显示 " - ENRAGED"，移动速度约翻倍
- [ ] 击败 Boss：显示 "PAGE CLEAR!"，然后翻页过渡并显示 "PAGE 2"；翻页后没有墨线、子弹和敌人，墨水满，铅笔屑保留
- [ ] 第 2 页刷怪明显更密（Prism 约 24 秒出现，Dog 约 42 秒），Boss 血量 52
- [ ] F4 在普通阶段和清场阶段都能直接跳到 Boss；在 Boss 战、翻页、暂停、选卡时按 F4 无效
- [ ] 用 F4 一路打到第 4 页（Boss 76 血）并击败：显示 "CLASS DISMISSED!"，然后进入结算，金币已保存
- [ ] 在 Boss 战中死亡：正常结算，血条和翻页遮罩不残留
- [ ] 翻页时弹出升级选卡：翻页动画暂停，选完后继续，卡片显示在纸的上层
- [ ] Esc 暂停时，页面倒计时和翻页动画都会停
- [ ] Boss 的难度能接受 ⚠️ 只能打背面可能偏难，可以先调 `backHalfAngle`、`moveSpeed`、`bulletEraseRadius`

## 9. 操作互换：左键画线、右键技能（收尾任务 0）
- [ ] 战斗中按住左键画线，松开结束这一笔；右键放出当前技能（Bait / Shield / Invensible），只受冷却限制
- [ ] 右键不会画线，左键不会放技能
- [ ] 墨水条下方的提示是 "Left Mouse draw  Right Mouse skill"；墨水耗尽时提示 "release Left Mouse"，松开左键后能再画
- [ ] 升级弹出便利贴时，左键点卡片：拿到模组，且**没有**在点击位置留下墨线；按住左键不放直到面板关闭，也不会落笔，松开再按才能画
- [ ] 用 1/2/3 键选卡时，如果左键一直按着，面板关闭后也要松开再按才画线
- [ ] Esc 暂停后，在暂停菜单的按钮上点左键不会画线；恢复游戏时左键还按着也不会落笔
- [ ] 结算面板（死亡或通关）上点 Restart / Menu 按钮不会画线
- [ ] 鼠标不在按钮上时（HUD 文字、经验条、页码、血条上方）照常能画线，不会被 HUD 挡住
- [ ] 暂停时按右键不放技能；选卡时按右键不放技能
- [ ] 老师注视期间按左键画线会被抓；按右键放技能不算画线（只看移动）
- [ ] F1 关掉墨线后左键无反应，右键技能照常

## 10. 长时间运行
- [ ] 连续玩 5 分钟以上：Hierarchy 里 `[ObjectPool]` 下的对象数量保持稳定，场景根节点没有残留的子弹或 `Smoke(Clone)`，Console 没有报错
- [ ] 完整打通 4 页后 Restart，再进一局，一切正常

---

## 11. 每局记录与 F9 调参面板（task/run-log）
记录文件在 `persistentDataPath/runs/`（Tools/Doodle → Open Run Logs 打开），文件名 `run_yyyyMMdd_HHmmss_结果.json`；时间都是"游戏时间"，不含暂停和选卡。
- [ ] 打一局直到死亡：Console 出现 `[RunLog] Saved ...run_..._Death.json`，Open Run Logs 能看到这个文件
- [ ] 用 F4 一路打通 4 页：生成 `..._Victory.json`；`pagesCleared` 为 4，`pages` 有 4 条，每条都有 `bossStartTime`（≥ 0）且 `cleared` 为 true
- [ ] 死亡记录里 `pageReached` 等于死时所在的页，最后一页 `cleared` 为 false；`deathCause` 是最后一次受伤的来源（如 `Bullet:BallBullet`、`Collision:Dog`、`Teacher`、`Laser:LaserShooter`）
- [ ] `ship` 和 `skill` 与菜单里选的一致；`date` 是开局时间；`durationSeconds` 和实际游玩时间大致相符（暂停的时间不算，`realSeconds` 算）
- [ ] 用 F3 升几级并选卡：`levelUps` 每级一条（时间递增），`mods` 按选择顺序列出 id、名字、时间和选卡时的等级；`finalLevel` 和结算面板的 LEVEL 一致
- [ ] `kills` 和 `killsByType` 各项之和相等，数目和自己数的大致相符；Boss 记为 `Boss:EraserKing`
- [ ] 只用墨线反弹子弹打死一只敌人：`killsByReflected` / `reflectKills` 增加；`bulletsReflected` ≥ 1
- [ ] 画圈圈死敌人：`loopsClosed` 增加、`loopKills` 和 `killsByLoop` 增加；只画圈不圈敌人时 `loopsClosed` 增加、`loopKills` 不变
- [ ] `killsByReflected + killsByLoop + killsByEnemyBullet + killsByAllyBullet + killsByOther` 等于 `kills`
- [ ] 被子弹、撞敌人、老师各打一次：`damageBySource` 分别有 `Bullet:...`、`Collision:...`、`Teacher`，`damageTaken` 等于各项之和；无敌期间被打不计
- [ ] 被老师抓一次：`teacherCaught` 为 1，`teacherPatrols` 等于出现过的预警次数
- [ ] `inkDrawn` 随画线变多（一整条墨水默认 12 单位），`strokes` 等于画了几笔
- [ ] Tools/Doodle → Summarize Run Logs：在 runs 目录生成 `summary.csv` 并在资源管理器里选中；每局一行，Excel 能直接打开，列包括每页用时（`pageN_seconds`）、每种敌人击杀（`kill_xxx`）、每种伤害来源（`dmg_xxx`）
- [ ] runs 目录为空时 Summarize 弹出提示，CSV 只有表头，不报错
- [ ] 中途 Esc → 回菜单或 Restart：默认**不**生成记录（`logAbandonedRuns` 打开后会生成 `_Abandoned.json`）
- [ ] 按 F9 打开面板：显示页码/阶段/剩余时间、本局时长、等级和经验、同屏敌人数和子弹数，数字随游戏变化；再按 F9 或点 Close 关闭
- [ ] 面板打开时游戏不暂停；按住左键（包括拖滑条）不会画线；打开面板时正在画的线立即结束
- [ ] 关掉面板后：左键画线正常；如果关面板时左键还按着，要松开再按才画线（不会自己冒出一笔）
- [ ] Spawn interval 拖到 0.25：刷怪明显变快（倒计时数字立刻缩短）；拖到 3：明显变慢；换页后倍率保留
- [ ] Enemy health 拖到 3：场上和之后出的敌人都要多打几下（画圈伤害 2 不再一圈圈死 BallShooter）；拖回 1 恢复，Boss 不受影响
- [ ] Ink capacity 拖到 2：墨水条上限翻倍（墨水恢复满后能画两倍长）；和 Long Refill 模组叠乘；拖回 1 恢复
- [ ] 调过参的局结束后，记录里 `tuningChanged` 为 true，`tune...` 是结束时的倍率；Restart 后面板倍率全部回到 1

---

## 设计上可能和你预期不同的地方（不算 bug，但请确认）
1. Boss 不继承 `BasicEnemy`，所以**激光和 Dog 冲撞都打不到 Boss**，倒戈敌人也不会去打 Boss。
2. 画圈不伤害已经倒戈的敌人，只会刷新它的倒戈计时。
3. 画圈伤害 2 会直接圈死大多数普通敌人，所以 Graffiti Turn 主要对墨盾怪这类血厚的敌人生效，触发可能偏少。
4. 被墨线反弹的子弹打中玩家时，同样吃 Speed Strip 的加速和 +1 伤害。
5. 8 个第一批模组全部满级后，再升级不会弹出卡片。
6. Dog 的冲撞能无视墨盾怪的护盾。
7. 从暂停菜单直接退出时，本局金币不会保存（和以前一样）。
8. 发布前要先把 `StreamingAssets/data.xml` 恢复成干净值：新安装的玩家会从它迁移存档。
