using System;
using System.Collections.Generic;

/// <summary>
/// 语言表：key → { 中文, 英文 }。玩家可见文字一律放这里，中文和英文都要填（调参面板、调试文字除外）。
/// 中文语气：学生上课走神在纸上涂鸦。带 {0} 的是格式参数（Loc.Format）。
/// 模组：mod.&lt;id&gt;.name / mod.&lt;id&gt;.desc；Boss：boss.&lt;类型名&gt;；卡片标签：tag.&lt;标签&gt;。
/// </summary>
public static class LocTable
{
    public static readonly Dictionary<string, string[]> Rows = new Dictionary<string, string[]>();

    /// <summary>场景 / 预制体里写死的英文文字（去掉首尾空白，区分大小写）→ key。</summary>
    public static readonly Dictionary<string, string> StaticTexts = new Dictionary<string, string>(StringComparer.Ordinal); // 区分大小写：只换场景里原样写死的文字，不误伤代码生成的大写标签

    static void A(string key, string zh, string en) { Rows[key] = new[] { zh, en }; }

    static void S(string english, string key, string zh)
    {
        A(key, zh, english);
        StaticTexts[english] = key;
    }

    static LocTable()
    {
        // ================= 场景里写死的文字（菜单、结算） =================
        S("Doodle Spaceship", "static.title", "涂鸦飞船");
        S("Buy", "static.buy", "购买");
        S("Select", "static.select", "选择");
        S("Shield", "static.shield", "护盾");
        S("Health", "static.health", "生命");
        S("Ink", "static.ink", "墨水");
        S("Ink Regen", "static.ink_regen", "回墨");
        S("Wallet", "static.wallet", "钱包");
        S("Game Over", "static.game_over", "下课铃响了");
        S("Use 20 components to create a bait.", "static.skill_bait", "用 20 个零件揉一个纸团诱饵。");
        S("Use 50 components to create 1 shield.", "static.skill_shield", "用 50 个零件贴 1 层胶带护盾。");
        S("Use 50 components for 2 seconds invensible.", "static.skill_invincible", "用 50 个零件涂上修正液，无敌 2 秒。");

        // ================= 菜单 / 结算 =================
        A("ui.buy_price", "购买：{0}", "BUY: {0}");
        A("ui.max", "满级", "MAX");
        A("ui.score", "得分：{0}", "SCORE: {0}");
        A("ui.language", "语言：中文", "LANGUAGE: EN");

        // ================= 设置（T11） =================
        A("settings.button", "设置", "SETTINGS");
        A("settings.title", "设置", "SETTINGS");
        A("settings.master", "主音量", "Volume");
        A("feedback.combo", "连击 ×{0}", "COMBO ×{0}");
        A("settings.music", "音乐", "Music");
        A("settings.sfx", "音效", "Sound FX");
        A("settings.shake", "屏幕震动", "Screen Shake");
        A("settings.fullscreen", "全屏", "Fullscreen");
        A("settings.language", "语言", "Language");
        A("settings.on", "开", "ON");
        A("settings.off", "关", "OFF");
        A("settings.close", "好了", "DONE");
        // ================= 涂鸦图鉴（T14） =================
        A("codex.button", "涂鸦图鉴", "DOODLE BOOK");
        A("codex.title", "涂鸦图鉴", "Doodle Book");
        A("codex.tab.enemies", "敌人", "Enemies");
        A("codex.tab.mods", "模组", "Mods");
        A("codex.tab.gear", "笔 / 文具 / 机身", "Pens / Tools / Hulls");
        A("codex.close", "合上", "CLOSE");
        A("codex.count", "已发现 {0} / {1}", "Found {0} / {1}");
        A("codex.stats", "累计击杀：{0}\n累计倒戈：{1}", "Total kills: {0}\nTimes turned: {1}");
        A("codex.stats_boss", "累计击败：{0}", "Times defeated: {0}");
        A("codex.locked_enemy", "还没在纸上见过它。", "Haven't met this one on paper yet.");
        A("codex.locked_mod", "还没拿到过。", "Not picked up yet.");
        A("codex.BallShooter.name", "纸团射手", "Ball Shooter");
        A("codex.BallShooter.desc", "射出会拐弯追你的纸团，最容易骗它去打别的敌人。", "Fires curving paper balls that chase you. Easiest to trick into hitting others.");
        A("codex.Prism.name", "三棱镜", "Prism");
        A("codex.Prism.desc", "蓄力后射出很快的直线弹。在它和你之间画一道线，就能原路弹回去。", "Charges, then fires a fast straight shot. A line between you bounces it right back.");
        A("codex.SpreadShooter.name", "散射怪", "Spread Shooter");
        A("codex.SpreadShooter.desc", "一次射出三发扇形子弹，覆盖面很大。", "Fires three bullets in a wide fan.");
        A("codex.LaserShooter.name", "激光怪", "Laser Shooter");
        A("codex.LaserShooter.desc", "射出贯穿的激光，墨线可以把它反射出去。", "Fires a piercing laser that your ink can reflect.");
        A("codex.Dog.name", "冲冲狗", "Dog");
        A("codex.Dog.desc", "靠近后蓄力直线冲刺，会顺路撞翻别的敌人。", "Winds up and dashes in a straight line, bowling over other enemies.");
        A("codex.Eraser.name", "橡皮怪", "Eraser");
        A("codex.Eraser.desc", "专门飞去擦掉你画的墨线，擦完会发一会儿呆。", "Flies over and erases your ink, then zones out for a moment.");
        A("codex.InkShield.name", "墨盾怪", "Ink Shield");
        A("codex.InkShield.desc", "护盾挡住普通子弹，只有反弹回去的子弹和画圈才伤得到它。", "Its shield blocks normal bullets. Only bounced bullets and loops hurt it.");
        A("codex.InkBlot.name", "墨渍", "Ink Blot");
        A("codex.InkBlot.desc", "慢慢追着你，中弹会分裂，还会吸掉墨线变大。", "Creeps after you, splits when hit, and soaks up ink to grow.");
        A("codex.BookKnight.name", "课本骑士", "Book Knight");
        A("codex.BookKnight.desc", "举着课本挡住正面的子弹，要从背后或侧面打它。", "Its textbook blocks bullets from the front. Hit it from behind or the side.");
        A("codex.ThumbtackMiner.name", "图钉怪", "Thumbtack Miner");
        A("codex.ThumbtackMiner.desc", "到处按图钉，碰到图钉会弹出一圈子弹。", "Plants thumbtacks everywhere. Touch one and it bursts into bullets.");
        A("codex.Calculator.name", "计算器怪", "Calculator");
        A("codex.Calculator.desc", "把子弹排成一个数字射出来，整排都能弹回去。", "Fires bullets shaped like a number. Bounce the whole row back.");
        A("codex.WhiteOut.name", "修正液怪", "White-Out");
        A("codex.WhiteOut.desc", "喷出一摊修正液：盖住的墨线被擦掉，里面也画不了线。", "Sprays correction fluid that erases ink and blocks drawing.");
        A("codex.GlueStick.name", "胶水怪", "Glue Stick");
        A("codex.TapeRacer.name", "涂改带小车", "Correction Tape Racer");
        A("codex.TapeRacer.desc", "直直地冲过去，留下的涂改带会擦掉碰到的墨线。", "Drives straight across. Its tape erases any ink line it touches.");
        A("codex.MultipleChoice.name", "选择题", "Multiple Choice");
        A("codex.MultipleChoice.desc", "一次射四颗，只有涂黑的那格是真的。虚线的不伤人，也弹不回去。", "Fires four, but only the filled box is real. Dashed ones can't hurt you or be bounced.");
        A("codex.GlueStick.desc", "一路涂胶水，粘住飞船，子弹经过也会变慢。", "Leaves a glue trail that slows your ship and any bullet passing through.");
        A("codex.Boss:EraserKing.desc", "冲刺撞墙后会发晕，背面是它的软肋。", "Gets dizzy after slamming into walls. Its back is the soft spot.");
        A("codex.Boss:Inkling.desc", "甩着墨水触手，触手露出弱点时记得圈住。", "Swings inky tentacles. Circle the weak points they expose.");
        A("codex.Boss:RedPenGrader.desc", "拿红笔批改你的纸：画叉、画勾、打零分。打掉笔帽卡扣，或者把红叉弹回去。", "Grades your page with crosses, checks and zeros. Break the cap latches, or bounce a cross back.");
        A("codex.Boss:PencilCarrier.desc", "炮台齐射，还会用直尺激光扫过整张纸。", "Turrets fire volleys while a ruler laser sweeps the page.");

        A("settings.reset_tutorial", "重置新手引导", "Reset Tutorial");
        A("settings.tutorial_reset_done", "好了，下一局重新教一遍。", "Done. The tutorial will play again next run.");

        // ================= 新手引导（T12） =================
        A("tut.move", "动动鼠标：飞船会跟着你的笔尖走。", "Move the mouse: your ship follows the pen tip.");
        A("tut.reflect", "按住左键画一道墨线，子弹碰到墨线会弹回去！", "Hold LEFT mouse to draw ink. Bullets bounce off your lines!");
        A("tut.lure", "把子弹弹回去打敌人：线画在子弹和敌人中间。", "Bounce bullets back into enemies: draw between them.");
        A("tut.loop", "画一个闭合的圈：圈里的子弹清掉，敌人受伤。", "Draw a closed loop: it clears bullets inside and hurts enemies.");
        A("tut.skill", "右键放技能（菜单里买的文具）。", "RIGHT click to use your skill (bought in the menu).");
        A("tut.teacher", "小心老师张望！看到预警时别动、别画线，不然会被抓。", "Watch out for the teacher! When warned, don't move or draw.");
        A("tut.weak_point", "Boss 溜了！圈住它的弱点（只有一次机会）。", "The boss slipped away! Circle its weak point (one chance only).");
        A("tut.ally", "被圈住没死的敌人倒戈了！它会帮你打一会儿，最后墨水爆开。", "That enemy survived your loop and switched sides! It fights for you, then bursts into ink.");
        A("settings.lang_in_game", "部分文字回到菜单后才会换语言", "Some text switches after returning to the menu");

        // ================= 纸页 HUD =================
        A("page.n", "第 {0} 页", "PAGE {0}");
        A("page.boss_incoming", "Boss 要来了", "BOSS INCOMING");
        A("page.boss", "Boss 战", "BOSS");
        A("page.break", "课间", "BREAK");
        A("page.clear", "画完了", "CLEAR");
        A("page.dismissed", "下课啦", "CLASS DISMISSED");
        A("banner.boss_incoming", "Boss 要来了！", "BOSS INCOMING");
        A("banner.page_clear", "这页画完了！", "PAGE CLEAR!");
        A("banner.class_dismissed", "下课啦！", "CLASS DISMISSED!");
        A("boss.enraged", "{0} - 暴走", "{0} - ENRAGED");
        A("boss.EraserKing", "橡皮大王", "ERASER KING");
        A("boss.Inkling", "墨水瓶章鱼", "INKLING");
        A("boss.PencilCarrier", "铅笔母舰", "PENCIL CARRIER");
        A("boss.RedPenGrader", "红笔老师", "RED PEN TEACHER");
        A("boss.redpen.cap_off", "笔帽飞了！", "THE CAP CAME OFF!");
        A("boss.redpen.zero", "零分！快从缺口跑出去！", "ZERO! Get out through the gap!");
        A("boss.wp.leaving", "它要溜了！", "IT'S SNEAKING OFF!");
        A("boss.wp.circle_it", "快圈住弱点！", "CIRCLE THE WEAK SPOT!");
        A("boss.wp.hit", "正中弱点！", "WEAK SPOT HIT!");
        A("boss.wp.miss", "圈空了……", "MISSED...");
        A("boss.wp.timeout", "弱点溜走了……", "TOO SLOW...");
        A("boss.wp.returning", "它回来了！", "IT'S BACK!");
        A("boss.wp.selfhit", "打到自己了！", "Self-hit!");

        // ================= 墨水 HUD =================
        A("ink.off", "墨线 关     F1 打开", "INK  OFF     F1  turn on");
        A("ink.out", "没墨了 - 先松开左键", "OUT OF INK  -  release Left Mouse");
        A("ink.drawing", "墨线 开     正在涂鸦……", "INK  ON     drawing...");
        A("ink.idle", "墨线 开     左键 画线     右键 文具     F1 关闭", "INK  ON     Left Mouse  draw     Right Mouse  skill     F1  off");

        // ================= 老师巡视 =================
        A("teacher.warning", "老师来了！", "TEACHER IS COMING");
        A("teacher.looking", "老师在看……", "LOOKING...");
        A("teacher.caught", "被抓到了！", "CAUGHT!");
        A("teacher.safe", "呼……好险", "PHEW...");
        A("teacher.status.off", "老师巡视 关     F2 打开", "TEACHER  OFF     F2  turn on");
        A("teacher.status.away", "老师不在", "TEACHER  AWAY");
        A("teacher.status.looking", "老师在看 - 别动！", "TEACHER  LOOKING - hold still!");
        A("teacher.status.coming", "老师要来了", "TEACHER  COMING");
        A("teacher.status.on", "老师巡视 开     F2 关闭", "TEACHER  ON     F2  off");
        A("teacher.caught_count", "被抓 {0} 次 · 下次扔 {1} 个板擦", "CAUGHT x{0}   next: {1} eraser(s)");

        // ================= 升级选卡 =================
        A("run.lv", "等级 {0}", "LV {0}");
        A("run.level_up", "升级啦！", "LEVEL UP!");
        A("run.pick_one", "挑一张便利贴", "Pick one sticky note");
        A("run.more", "{0}  （还有 {1} 次）", "{0}  (+{1} more)");
        A("run.super_subtitle", "超级模组！挑一张粉色便利贴", "SUPER MOD! Pick one pink note");
        A("run.loadout", "笔：{0}   文具：{1}   机身：{2}", "PEN: {0}   TOOL: {1}   HULL: {2}");
        A("run.none", "无", "none");
        A("run.summary", "等级 {0}   {1}\n模组：{2}", "LEVEL {0}   {1}\nMODS: {2}");
        A("slot.pen", "笔", "PEN");
        A("slot.tool", "文具", "TOOL");
        A("slot.hull", "机身", "HULL");
        A("slot.super", "超级", "SUPER");
        A("slot.sub.pen", "选一支笔", "Pick your pen");
        A("slot.sub.tool", "选一件文具（右键使用）", "Pick your tool (right click)");
        A("slot.sub.hull", "给这局的飞船挑个特性", "Pick a hull trait for this run");

        A("tag.ink", "墨水", "INK");
        A("tag.reflect", "反弹", "REFLECT");
        A("tag.loop", "画圈", "LOOP");
        A("tag.defense", "防御", "DEFENSE");
        A("tag.ally", "倒戈", "ALLY");
        A("tag.xp", "经验", "XP");
        A("tag.bullet", "子弹", "BULLET");
        A("tag.teacher", "老师", "TEACHER");
        A("tag.super", "超级", "SUPER");
        A("tag.tool", "文具", "TOOL");
        A("tag.pen", "笔", "PEN");
        A("tag.hull", "机身", "HULL");
        A("tag.bonus", "奖励", "BONUS");

        // ---- 第一批模组 ----
        Mod("long_refill", "长效笔芯", "墨水上限 +30%。", "Long Refill", "Ink capacity +30%.");
        Mod("quick_dry_ink", "速干墨水", "墨线多留 2 秒。", "Quick-Dry Ink", "Ink lines last 2s longer.");
        Mod("thick_marker", "粗头马克笔", "墨线更粗，反弹范围更大。", "Thick Marker", "Thicker ink lines. Wider bounce area.");
        Mod("speed_strip", "加速贴纸", "反弹的子弹：速度 +50%，伤害 +1。", "Speed Strip", "Bounced bullets: +50% speed, +1 damage.");
        Mod("split_nib", "分叉笔尖", "反弹的子弹一分为二。", "Split Nib", "Bounced bullets split into 2.");
        Mod("loop_practice", "画圈练习", "画圈返还的墨水 +50%。", "Loop Practice", "Loops refund +50% ink.");
        Mod("blackout", "涂黑", "画圈伤害 +1。", "Blackout", "Loop damage +1.");
        Mod("paper_armor", "纸板盔甲", "生命上限 +1，并回复 1 点。", "Paper Armor", "Max health +1 and heal 1.");
        // ---- 第二批模组 ----
        Mod("graffiti_turn", "涂鸦策反", "画圈没圈死的敌人倒戈 6 秒，结束时墨水爆开。", "Graffiti Turn", "Enemies surviving a loop switch sides for 6s, then burst into ink.");
        Mod("red_ink", "红墨水", "倒戈敌人的子弹会追着敌人飞。", "Red Ink", "Turned enemies' bullets seek enemies.");
        Mod("whole_class", "全班起立", "倒戈时间 +3 秒，同时多策反 2 个敌人。", "Whole Class", "Turn time +3s. Turn 2 more enemies at once.");
        Mod("yearbook", "毕业纪念册", "倒戈敌人死后掉双倍铅笔屑。", "Yearbook", "Turned enemies drop 2x shavings on death.");
        Mod("overtime", "拖堂", "倒戈的敌人多帮你 2 秒。", "Overtime", "Turned enemies stay turned 2s longer.");
        Mod("study_group", "学习小组", "同时倒戈的敌人上限 +1。", "Study Group", "Turn 1 more enemy at once.");
        Mod("leaky_pen", "漏墨钢笔", "倒戈结束时的墨水爆开：伤害 +1，范围 +25%。", "Leaky Pen", "Turned enemies' final ink burst: +1 damage, +25% radius.");
        Mod("heavy_ink", "浓墨", "子弹对敌人的伤害 +1。", "Heavy Ink", "Bullets deal +1 damage to enemies.");
        Mod("bleed_through", "力透纸背", "子弹多穿透 1 个敌人。", "Bleed Through", "Bullets pierce 1 more enemy.");
        Mod("graze_refill", "擦边蘸墨", "子弹擦身而过时回墨。", "Graze Refill", "Bullets grazing you refill ink.");
        Mod("double_tape", "双面胶", "每升 5 级回复 1 点生命。", "Double Tape", "Heal 1 every 5 levels.");
        // ---- 第三批：主题模组 ----
        Mod("act_natural", "假装认真听讲", "老师看过来却没抓到你：附近的子弹减速 50%。", "Act Natural", "Teacher looking, not caught: nearby bullets slow 50%.");
        Mod("desk_cover", "课本挡脸", "被抓时扣护盾而不是生命，每页一次。", "Desk Cover", "Caught: lose a shield, not health. Once per page.");
        Mod("passing_notes", "传小纸条", "老师巡视时，敌人也不敢开火。", "Passing Notes", "During patrols, enemies stop shooting too.");
        // ---- 超级模组 ----
        Mod("doodle_master", "涂鸦大师", "子弹飞 1 秒后变成自己人。敌人来得快 25%。", "Doodle Master", "Bullets turn friendly after 1s. Enemies spawn 25% faster.");
        Mod("one_stroke_art", "一笔画", "画的圈留在纸上 5 秒，变成策反敌人的区域。", "One-Stroke Art", "Loops stay 5s as zones that turn enemies.");
        Mod("ruler_compass", "尺规作图", "笔画自动拉直。直线反弹伤害翻倍。", "Ruler & Compass", "Strokes snap straight. Straight bounces deal 2x damage.");
        Mod("carbon_copy", "复写纸", "镜像分身照着你的墨线画，还会帮你吸引火力。", "Carbon Copy", "A mirrored twin copies your lines and draws fire.");
        Mod("passed_note_network", "纸条情报网", "老师巡视时画线也不会被抓。", "Passed Note Network", "Draw during patrols without getting caught.");
        // ---- 装备槽：笔 ----
        Mod("pen_pencil", "铅笔", "墨线会反弹子弹。", "Pencil", "Ink lines bounce bullets.");
        Mod("pen_fountain", "钢笔", "不反弹。碰到墨线的敌人受 1 点伤害。", "Fountain Pen", "No bounce. Enemies touching the ink take 1 damage.");
        Mod("pen_highlighter", "荧光笔", "子弹沿着线滑到一端再飞出去。", "Highlighter", "Bullets slide along the line and fly out its end.");
        Mod("pen_correctiontape", "修正带", "白墙：挡住敌人和子弹。留得更久，更费墨。", "Correction Tape", "Wall: stops enemies and bullets. Lasts longer, costs more ink.");
        // ---- 装备槽：文具（技能） ----
        Mod("tool_Bait", "纸团", "扔出一个诱饵，子弹和敌人都追着它跑。", "Paper Ball", "Throw a bait. Bullets and enemies chase it.");
        Mod("tool_Shield", "胶带护盾", "获得护盾。", "Tape Shield", "Gain shield points.");
        Mod("tool_Invensible", "修正液", "短时间内无敌。", "Correction Fluid", "Become invincible for a short time.");
        A("tool.generic_desc", "右键使用这个技能。", "Use this skill with right click.");
        // ---- 装备槽：机身（描述带参数） ----
        Mod("hull_paper_plane", "纸飞机", "墨水 {0}，生命上限 {1}。", "Paper Plane", "{0} ink, {1} max HP.");
        Mod("hull_ufo_mode", "UFO 模式", "能被打中的范围变小（{0}）。", "UFO Mode", "Smaller hitbox ({0}).");
        Mod("hull_pencil_tank", "铅笔坦克", "生命上限 {0}，墨水 {1}。", "Pencil Tank", "{0} max HP, {1} ink.");
        // ---- 兜底奖励卡（T6，描述带参数） ----
        Mod("fallback_heal", "课间零食", "回复 {0} 点生命。", "Snack Break", "Restore {0} health.");
        Mod("fallback_coins", "午饭钱", "+{0} 金币。", "Lunch Money", "+{0} coins.");
        Mod("fallback_ink", "备用墨囊", "墨水上限 +{0}%。", "Spare Cartridge", "Max ink +{0}%.");

        // ================= 课间 =================
        A("break.title", "课间休息", "BREAK TIME");
        A("break.sub", "选一个   （铅笔屑：{0}）", "Pick one   (shavings: {0})");
        A("break.back", "返回", "BACK");
        A("node.shop.title", "小卖部", "Snack Shop");
        A("node.shop.body", "用铅笔屑换 1 个模组（{0} 选 1）。", "Trade pencil shavings for 1 mod (pick from {0}).");
        A("node.shop.cost_have", "价格 {0}   持有 {1}", "COST {0}   HAVE {1}");
        A("node.shop.need_have", "需要 {0}   持有 {1}", "NEED {0}   HAVE {1}");
        A("node.shop.sold_out", "卖光了", "SOLD OUT");
        A("node.desk.title", "同桌", "Desk Mate");
        A("node.desk.body", "同桌找你有事，二选一。", "Something happens. Choose 1 of 2.");
        A("node.desk.footer", "事件", "EVENT");
        A("node.paper.title", "换张纸", "Swap Paper");
        A("node.paper.body", "偷看下一页的 2 张纸，挑一张。纸决定敌人的组成。", "Peek at 2 sheets for the next page and pick one. It decides the enemy mix.");
        A("node.paper.footer", "下一页", "NEXT PAGE");
        A("node.nap.title", "趴桌小睡", "Nap");
        A("node.nap.body", "回复 {0} 点生命。", "Heal {0} HP.");
        A("node.nap.footer", "休息", "REST");
        A("shop.title", "小卖部", "SNACK SHOP");
        A("shop.sub", "铅笔屑：{0}   每样 {1}", "Shavings: {0}   each costs {1}");
        A("shop.cost", "价格 {0}", "COST {0}");
        A("desk.title", "同桌", "DESK MATE");
        A("desk.footer", "同桌", "DESK MATE");
        A("desk.e0.prompt", "同桌偷偷递给你一包零食。", "Your desk mate offers you a snack.");
        A("desk.e0.a.title", "咬一口", "Take a bite");
        A("desk.e0.a.body", "生命上限 +{0}。", "+{0} max HP.");
        A("desk.e0.b.title", "交换作业", "Swap homework");
        A("desk.e0.b.body", "下一页敌人 +{0}%，获得 {1} 个模组。", "Next page enemies +{0}%, gain {1} mods.");
        A("desk.e1.prompt", "同桌想跟你换笔。", "Your desk mate wants to trade pens.");
        A("desk.e1.a.title", "换新笔芯", "Fresh refill");
        A("desk.e1.a.body", "本局墨水上限 +{0}%。", "Ink capacity +{0}% for this run.");
        A("desk.e1.b.title", "闪粉中性笔", "Fancy gel pen");
        A("desk.e1.b.body", "获得 1 个模组。下一页精英 +{0}%。", "Gain 1 mod. Next page elites +{0}%.");
        A("desk.e2.prompt", "同桌想抄你的笔记。", "Your desk mate wants to copy your notes.");
        A("desk.e2.a.title", "借给同桌", "Let them");
        A("desk.e2.a.body", "同桌付你 {0} 个铅笔屑。", "They pay you {0} shavings.");
        A("desk.e2.b.title", "捂住本子", "Cover your page");
        A("desk.e2.b.body", "下一页敌人 +{0}%、精英 +{1}%，获得 {2} 个模组。", "Next page enemies +{0}% and elites +{1}%, gain {2} mods.");
        A("paper.title", "换张纸", "SWAP PAPER");
        A("paper.sub", "给第 {0} 页挑一张纸", "Pick the sheet for page {0}");
        A("paper.style0", "方格纸", "Graph Paper");
        A("paper.style1", "横线本", "Lined Paper");
        A("paper.style2", "草稿纸", "Scratch Paper");
        A("paper.style3", "试卷", "Exam Sheet");
        A("paper.bias.shooters", "射手多，冲撞的少。", "More shooters, fewer chargers.");
        A("paper.bias.chargers", "冲撞的多（小狗、墨渍、橡皮、图钉），射手少。", "More chargers (dogs, blots, erasers, tacks), fewer shooters.");
        A("paper.bias.normal", "正常搭配。", "Normal mix.");
        A("paper.footer.shooters", "射手", "SHOOTERS");
        A("paper.footer.chargers", "冲撞", "CHARGERS");
    }

    static void Mod(string id, string zhName, string zhDesc, string enName, string enDesc)
    {
        A("mod." + id + ".name", zhName, enName);
        A("mod." + id + ".desc", zhDesc, enDesc);
    }
}
