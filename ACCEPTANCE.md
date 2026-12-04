# 验收清单（第一批任务 1–8 @ 5c56241，以及之后的收尾改动）

所有改动只做过编译检查，**都还没在 Unity 里跑过**。建议按下面的顺序测：存档 → 菜单 → 战斗基础 → 局内成长 → 巡视 → 页与 Boss → 长时间。

**操作**：左键按住画线 · 右键放技能 · Esc 暂停（12 月 3 日起左右键互换）
**调试键**：F1 墨线开关 · F2 老师巡视开关 · F3 立即升级 · F4 跳到本页 Boss · F5 循环切换笔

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
- [ ] 结算面板显示 "LEVEL n   PEN: ...   TOOL: ...   HULL: ..."，下一行 "MODS: ..."（装备槽见第 14 节；前三次升级是装备槽，测普通模组时先用 F3 把三个槽选掉）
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

## 11. 菜单购买飞船和技能（修复任务 fix-menu-buy）
准备：先 `Tools > Doodle > Delete Save`，再打开 `save.json`（`Tools > Doodle > Open Save Folder`）把 `"coins"` 改成 `1000` 保存；或者打一局赚金币。需要看日志时，在 Menu 场景 Canvas 上的 MenuController 勾选 `Debug Log`。
- [ ] **直接以 Menu 场景进入 Play**：飞船面板和技能面板都显示，Console 没有 `NullReferenceException`（以前 `Ships.InitShip` 会空引用）
- [ ] **从战斗场景回到菜单**（暂停 > Menu 或结算 > Menu）：同样两个面板都显示，Console 无报错，金币数字正确
- [ ] Rocket 显示 Select；Plane 显示 "BUY: 100"，UFO 显示 "BUY: 500"；Shield "BUY: 100"、Bait "BUY: 200"、Invensible "BUY: 400"（价格不是 0）
- [ ] 金币 1000 时点 Plane 的 BUY：按钮立刻变成 Select，左上金币变成 900；Plane 的墨水升级 "+价格" 按钮随之出现
- [ ] 依次买 Shield、Bait、Invensible（三个技能都要试，Invensible 的按钮也有效）：每次按钮变 Select，金币分别扣 100 / 200 / 400
- [ ] 买完后打开 `save.json`：对应条目 `"unlocked": true`，`"coins"` 与界面一致（已立即写盘）
- [ ] 买完点 Select 能选中；退出 Play 再进 Menu，已买的仍是 Select、金币不变、选中的飞船/技能保持
- [ ] 金币不够时（例如剩 100 去买 UFO）点 BUY：没有任何变化，金币不变，Console 无报错（开着 Debug Log 时只会看到 `[MenuBuy] ... failed`）
- [ ] 开着 Debug Log 时，左键点任意位置会打印 `[MenuBuy] Click at ... | #0 ...`，点 BUY 时 #0 是 `.../BuyButton` 或 `.../Buy` 本身或它的 Text（说明没被挡住）

## 12. 第 2 页 Boss：墨水瓶章鱼 Inkling（任务 4）
- [ ] 第 1 页的 Boss 仍是 Eraser King；第 2 页 Boss 横幅和血条名字是 "INKLING"；第 3、4 页又是 Eraser King
- [ ] Shift+F4（普通阶段或清场阶段）：直接清场并出第 2 页的 Inkling，页码显示 "PAGE 2 | BOSS"；不按 Shift 的 F4 仍是跳到本页 Boss
- [ ] Inkling 从屏幕上方落到纸面中上部后不再移动（只有轻微上下浮动）；黑色轮廓的墨水瓶倒扣着，两只眼睛的瞳孔跟着飞船转
- [ ] 瓶口伸出 4 条黑色墨水触手，向下张开、末端向外卷，并缓慢摆动
- [ ] 每条触手大约每 3 秒从末端吐出一颗深色墨点子弹（4 条错开，不同时吐），墨点追踪飞船，能被墨线反弹；普通 BallShooter 的子弹颜色不受影响
- [ ] 用墨线把墨点（或召唤物的子弹）反弹到某条触手上：只有这条触手闪红，血条下降；刚吐出的墨点不会打中吐它的触手
- [ ] 一条触手吃满 10 点伤害：缩回瓶口消失，原位置留下一摊墨迹，不再吐弹；其他触手照常
- [ ] 第一阶段子弹打到瓶身：不掉血，子弹被弹开，瓶身闪蓝
- [ ] 4 条触手全部打断：瓶身抖动，名字变成 "INKLING - ENRAGED"，血条变橙；此后子弹打瓶身会闪红并掉血
- [ ] 血条从满到空 = 4×10（触手）+ 30（本体），打断 4 条触手后血条约剩 43%
- [ ] 第二阶段约 3 秒后第一次喷墨，之后每 8 秒一次：一团半透明黑墨从瓶口飞出，盖住约 1/3 屏幕约 4 秒后淡出；墨团挡住飞船、敌人和子弹的画面，但子弹照常穿过、照常能被墨线反弹
- [ ] 第二阶段约 4 秒后第一次召唤，之后每 10 秒召唤 2 只 Dog（场上召唤物最多 6 只）
- [ ] 画圈圈住瓶身或触手：不掉血；圈内的子弹会被清掉，圈内的 Dog 会受伤
- [ ] 飞船撞到瓶身或触手会受伤（遵守受击无敌）
- [ ] 击败 Inkling：烟雾、"PAGE CLEAR!"，墨迹和墨团随 Boss 消失，翻到 "PAGE 3"，第 3 页 Boss 是 Eraser King
- [ ] Inkling 战中暂停（Esc）或升级选卡：触手停止摆动和吐弹，墨团不消退
- [ ] Inkling 战中死亡：正常结算，不残留墨团、血条
- [ ] Eraser King 行为不变：第 1 页按 F4 对比第 8 节的各条（三行横扫、只能打背面、擦线擦弹、每 6 秒召唤 BallShooter、半血狂暴、第 1 页血量 40）
- [ ] 难度能接受 ⚠️ 可以先调 `Inkling` 的 `shootInterval`、`tentacleHealth`、`tentacleLength`、`splashAlpha`、`summonInterval`

## 13. 新敌人第二批：墨渍、课本骑士、图钉怪（task/enemies-batch2）
提示：三种敌人都是代码生成的（没有预制体），Hierarchy 里叫 `InkBlot(Clone)`、`BookKnight(Clone)`、`ThumbtackMiner(Clone)`；模板挂在 DontDestroyOnLoad 下未激活的 `[Batch2EnemyTemplates]` 里，不会出现在战场上。想快速看到它们，可以在 GameController 的 Spawn Settings → Rule Overrides 里把 `InkBlot` / `BookKnight` / `ThumbtackMiner` 的解锁时间改成 0（测完改回）。

出现时间
- [ ] 第 1 页约 60 秒第一次出现墨渍（Ink Blot），约 100 秒出现课本骑士（Book Knight），约 130 秒出现图钉怪（Thumbtack Miner）；新敌人解锁后的下一只必定是它
- [ ] 三种敌人和其他敌人大小相近（不会明显大一圈或小一圈），是黑色笔触的涂鸦，排序在纸面之上
- [ ] 第 1 页 Boss 战期间（以及清场、翻页期间）不会刷出这三种敌人；第 2 页起解锁时间按页缩放（会更早出现）

墨渍 Ink Blot
- [ ] 深蓝黑色的一团墨水，带两只小眼睛，会轻微"呼吸"；进场后慢慢追玩家（有诱饵时追诱饵），不发射子弹
- [ ] 碰到玩家：玩家扣 1 血（有受击无敌），墨渍往后弹开一小段再继续追
- [ ] 被子弹打中（引其他敌人的子弹，或用墨线反弹的子弹）：分裂成 2 个小墨渍，向两边弹开；原来那只算击杀，掉铅笔屑
- [ ] 小墨渍约是原来 0.6 倍大、追得更快；再被子弹打中直接死亡（掉铅笔屑），不会继续分裂
- [ ] 画一个圈圈住大墨渍：直接死亡，不分裂
- [ ] 让墨渍碰到一笔墨线：那一整笔被吸走（短暂的残影），墨渍明显变大一点；连续喂墨线最多变到 1.5 倍
- [ ] 变大的墨渍被子弹打中：不分裂，子弹被吃掉，墨渍缩小一级；缩回原大小后再中弹才分裂 —— 可以把它喂大挡在自己和射手之间当盾
- [ ] F1 关掉墨线后，墨渍不再吸线（照常追人）

课本骑士 Book Knight
- [ ] 圆脑袋戴头盔，前方举着一本浅蓝色课本；就位后慢慢转向玩家（大约 55°/秒，快速绕到它背后时它跟不上）
- [ ] 大约每 3 秒在面向玩家时发射一颗直线弹（Prism 的子弹）；背对玩家时不开火，转过来后立刻开火
- [ ] 子弹打在课本一侧（正面 120°）：不掉血，课本闪蓝并向前顶一下，子弹残影被弹飞 —— 反馈明显
- [ ] 子弹从背面或侧面打中：身体闪红并掉血；共 3 血，打死掉铅笔屑
- [ ] 画圈能伤到它（不受课本保护）
- [ ] 课本扫到墨线：那一笔被整笔擦掉（灰色残影）；身体和背后碰到墨线不会擦
- [ ] 飞船正面撞上课本：骑士不掉血（玩家照常因碰撞扣血）

图钉怪 Thumbtack Miner
- [ ] 戴黄色安全帽、六条腿；就位后在场上随机游走（不会走出屏幕），走路时左右摇晃
- [ ] 约每 4 秒停下按一枚红色图钉；图钉先半透明约 0.5 秒（此时碰到不伤人），然后变实
- [ ] 同一只图钉怪的图钉最多 4 枚：按第 5 枚时最旧的那枚冒烟消失
- [ ] 飞船碰到图钉：扣 1 血；图钉不会消失，飞船停在图钉上时，受击无敌（1 秒）结束后会再扣（完全静止时物理休眠可能不再触发，属正常）
- [ ] 子弹打中图钉：图钉消失，向四周弹出 4 颗子弹；这 4 颗能打死附近的敌人（也会打到玩家）
- [ ] 画一笔墨线碰到图钉：同样弹出 4 颗子弹
- [ ] 图钉按在已有的墨线上：那一笔墨线不会淡出（一直保持不透明），图钉消失后才继续正常淡出；被钉住的这笔墨线不会引爆这枚图钉
- [ ] 图钉约 20 秒后自己消失（最后 2 秒闪烁）；图钉怪死后，它的图钉照常留到时间结束
- [ ] 翻页时场上所有图钉消失

倒戈（需要 Graffiti Turn 模组；可以用 F3 连续升级去拿）
- [ ] 圈住墨渍让它倒戈（变红）：它改为追最近的敌人，撞上去让敌人掉 2 血（自己掉 1 血）；不伤玩家，也不再吸墨线
- [ ] 倒戈的大墨渍被敌人的子弹打中分裂：两个小墨渍也是红色的倒戈状态，倒戈剩余时间和原来一样
- [ ] 倒戈的课本骑士：转向最近的敌人并朝它开火，子弹不伤玩家；课本不再擦玩家的墨线；场上没有敌人时不开火
- [ ] 倒戈的图钉怪：朝敌人附近游走，按下的图钉是浅红色的倒戈图钉，不伤玩家；敌人碰到它就弹出 4 颗倒戈子弹（不伤玩家）
- [ ] 倒戈结束后三种敌人恢复原色和原行为

稳定性
- [ ] 三种敌人同屏打 3 分钟以上：Console 没有报错（特别是 NullReference、对象池、TargetService 相关）
- [ ] `[ObjectPool]` 下有 `Thumbtack(Clone)`，图钉消失后回池（变成未激活），数量不会一直涨
- [ ] 场上没有残留的 `InkEraseFx`、`BossBounceFx`；根节点只多一个 `[Batch2Runner]`
- [ ] Restart、回菜单再进 Main：三种敌人照常出现，没有报错
- [ ] ⚠️ 难度：墨渍分裂后的小墨渍、图钉弹射、课本骑士的正面都可能偏难或偏易，先调 `EnemyInkBlot.chaseSpeed`、`Thumbtack.burstBulletSpeed`、`EnemyBookKnight.guardHalfAngle` / `turnSpeed`（这些是代码默认值：改代码或在运行时改克隆体）

## 14. 装备槽与新笔（task/loadout-pens）
建议先在菜单里把 Bait / Shield / Invensible 至少解锁一个（或用 Delete Save And Re-migrate Legacy XML 拿到全解锁存档）。

**升级顺序**
- [ ] 第 1 次升级：副标题 "Pick your pen"，3 张便利贴 Fountain Pen / Highlighter / Correction Tape，右上角有深蓝底黄字的 "PEN" 标签
- [ ] 第 2 次升级：副标题 "Pick your tool (right click)"，只出现**已解锁**的技能（Paper Ball = Bait、Tape Shield = Shield、Correction Fluid = Invensible），标签 "TOOL"
- [ ] 第 3 次升级：副标题 "Pick a hull trait for this run"，Paper Plane / UFO Mode / Pencil Tank，标签 "HULL"
- [ ] 第 4 次起：普通模组卡片（没有槽位标签，副标题 "Pick one sticky note"）
- [ ] 删档（Delete Save，没有任何技能）后：第 1 次选笔，第 2 次直接是 HULL，第 3 次起普通模组
- [ ] 连按三次 F3：PEN → TOOL → HULL 三组卡片依次弹出，副标题带 "(+n more)"，全部选完才恢复时间
- [ ] 屏幕右下角显示 "PEN: ...   TOOL: ...   HULL: ..."，选完后立即更新；没选文具时 TOOL 显示菜单里的技能
- [ ] Restart 后笔回到 Pencil，装备槽重新从 PEN 开始

**四支笔**（F5 循环切换，Console 打印 "[RunManager] Pen -> ..."；只影响之后新画的线，场上已有的线保持原效果）
- [ ] Pencil：深蓝墨线、颗粒纹理，反弹子弹，与以前完全一致（反弹角度、拐角、Split Nib 等）
- [ ] Fountain Pen：线是更深更纯的蓝色、略粗。子弹**直接穿过**，不反弹
- [ ] Fountain Pen：在一只 2 血以上的敌人（InkShield 等）身上画一笔：立刻掉 1 血；线还在时约每 1 秒再掉 1 血；换一笔再碰会再掉 1 血（冷却按笔计）；每次掉血加金币，打死会掉铅笔屑
- [ ] Fountain Pen：倒戈中的敌人碰线不掉血；激光和 Dog 冲刺穿过钢笔线（不反射）
- [ ] Highlighter：亮黄色、半透明、明显更粗的线
- [ ] Highlighter：画完一笔后，子弹碰到线被"吸住"，沿线滑到它前进方向那一端，从端点沿切线方向飞出；飞出的子弹不再追踪，能误伤敌人、能打破墨盾
- [ ] Highlighter：**正在画**的线上，子弹一律滑向起点那一端，不会滑进飞船
- [ ] Highlighter：拿了 Speed Strip / Split Nib 时，飞出的子弹会加速、分裂（和反弹一样触发）
- [ ] Highlighter：子弹滑行中线被橡皮怪擦掉、淡出或画圈：子弹从当前位置沿切线飞出，不卡住、不报错
- [ ] Correction Tape：白色粗线，带灰色描边，在纸上看得清
- [ ] Correction Tape：子弹撞上直接消失（冒烟），不反弹
- [ ] Correction Tape：正在飞向就位点的敌人撞到墙会停在墙边，墙消失后继续飞；在敌人身上画墙会把它推到原来那一侧
- [ ] Correction Tape：留存时间约 7 秒（默认 4 秒 × 1.75）；同样长度的线消耗约 1.8 倍墨水
- [ ] Correction Tape：Dog 冲刺和激光碰到墙会反射
- [ ] 四支笔都能画圈：清掉圈内子弹、伤害圈内敌人、返还墨水、画圈特效，和以前一样（修正带画圈更费墨）
- [ ] 橡皮怪、Eraser King 能擦掉任何笔画的线

**文具（Tool）**
- [ ] 菜单选 Invensible，局内 TOOL 选 Tape Shield：右键加护盾，屏幕上的技能图标换成 Shield 的，Invensible 的图标消失
- [ ] 菜单没有选技能、但解锁过技能：TOOL 选完后右键可以用新技能
- [ ] 选和菜单相同的技能：没有变化，冷却正常

**飞船特性（Hull）**
- [ ] Paper Plane：生命格少 1 个（例如 5 → 4，满血时当前血也是 4），墨水条变长约 30%
- [ ] UFO Mode：受击范围明显变小（子弹擦着飞船边缘飞过不再掉血）；Rocket / Plane / UFO 三种飞船都要试
- [ ] Pencil Tank：多 2 个生命格并回满这 2 格，墨水上限约 -20%
- [ ] Paper Plane 后再拿 Paper Armor：生命格正常增加，护盾格仍排在最后

**原有模组仍然生效**
- [ ] 选笔之后再拿 Long Refill / Thick Marker / Quick-Dry Ink：对新笔的线同样生效（更长墨水、更粗、更久）
- [ ] Loop Practice / Blackout / Graffiti Turn 对所有笔的画圈都生效
- [ ] 结算面板：第一行 "LEVEL n   PEN: Highlighter   TOOL: Tape Shield   HULL: UFO Mode"，第二行 "MODS: ..."，两行都不出框

---

## 15. 每局记录与 F9 调参面板（task/run-log）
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
- [ ] 记录里的 `pen` / `tool` / `hullTrait` 是本局在装备槽里选的（例如 Highlighter / Shield / Paper Plane）；用 F5 换过笔则记最后一支；没到第 3 次升级就死，没选的槽为空，`penChosen` 为 false 时 `pen` 是默认 Pencil
- [ ] Summarize Run Logs 生成的 CSV 里有 pen、penChosen、tool、hullTrait 四列，和 JSON 一致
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

## 16. 纸面与翻页表现（任务 8，`task/paper-visuals`）
- [ ] 进入战斗：背景是**方格纸**（浅蓝网格，每 5 格一条稍深的线），原来的背景图不再出现
- [ ] 屏幕四周露出一圈**纸边**：纸的右下方有下层纸页的边和投影，最外面是木纹桌面
- [ ] 纸边和实际边界对齐：把鼠标甩到屏幕四个边和四个角，飞船中心正好停在纸边上（不会停在纸里面一截，也不会跑到桌面上）
- [ ] 墨线、子弹、敌人、铅笔屑、Boss 都画在纸面之上，清晰可见；网格线不会盖住任何单位
- [ ] 用 F4 打掉第 1 页 Boss：显示 "PAGE CLEAR!"，约 1.5 秒后画面定格；随后旧纸从**右下角掀起**、卷向左上并翻走（能看到纸的背面和卷边下的阴影），约 1 秒，露出新纸面和飞船，同时显示 "PAGE 2"
- [ ] 第 2 页是**横线纸**：浅蓝横线，左侧红色双竖线边距，边距左边有 3 个活页孔
- [ ] 第 3 页是**草稿纸**：微黄纸色，有很淡的被擦掉的算式、几处被划掉/乱涂掉的算式和橡皮擦痕
- [ ] 第 4 页是**试卷背面**：白纸，隐约透出镜像的题号（1.–6.）、文字条、左上角镜像的 SCORE 分数框和右上角镜像的 NAME 栏
- [ ] 四页纸面各不相同；同一局里同一页每次进入看起来一样（固定种子）
- [ ] 卷页动画期间游戏是暂停的：飞船不动、铅笔屑不被吸、没有敌人和子弹；动画结束后才恢复
- [ ] 从画面定格到新纸面出现的整个过程中**不会受伤**（定格时场上还有召唤物的子弹也一样）
- [ ] 卷页动画中按 Esc：动画停住；在暂停菜单点 Resume 后动画继续，结束后游戏正常进行（不会卡在暂停）
- [ ] 卷页时弹出升级选卡（例如在定格前刚好吸到铅笔屑）：选完卡后动画继续，结束后游戏正常
- [ ] 原来那张从右侧滑入的横线纸遮罩不再出现（被卷页动画代替）
- [ ] 打通第 4 页：显示 "CLASS DISMISSED!" 后直接进结算，没有卷页动画，结算面板上没有残留的冻结画面
- [ ] 翻页前后帧率没有明显下降；画面定格的那一下可能有一次很短的卡顿（在生成下一页纹理），被定格画面挡住，应该看不出来
- [ ] Profiler 里背景只有一张静态纹理（约 1800×1100，每页一张），卷页期间额外一张屏幕大小的 RenderTexture，结束后释放
- [ ] 改变 Game 窗口比例（例如 16:9 → 4:3）：约 0.5 秒内纸面重新生成，纸边仍然对齐飞船的活动边界
- [ ] 在第 2 页以后死亡并 Restart：新的一局从方格纸开始，时间流速正常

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
9. 装备槽：Pen 槽默认只给三支新笔，不给 Pencil（`RunManager.loadout.offerPencil` 打开后给 4 张）。
10. 钢笔线不反射激光和 Dog；荧光笔和修正带仍然反射（修正带对激光是反射而不是挡住）。
11. 修正带画圈也按 1.8 倍扣墨水（画圈的效果和返还不变）。
12. 荧光笔飞出的子弹算"被墨线反弹"，所以也吃 Speed Strip / Split Nib，也能伤到玩家。
