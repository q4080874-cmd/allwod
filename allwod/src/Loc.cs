using System.Globalization;

namespace AllWod;

public enum Lang { Zh, En, Ja }

/// <summary>界面语言。读取输出不随语言变化，只有界面文字与新建实例的默认名跟着走。</summary>
public static class Loc
{
    public static Lang Current { get; private set; } = Lang.Zh;
    public static event Action? Changed;

    private static readonly Dictionary<string, (string En, string Ja)> Table = new();
    private static void Add(string zh, string en, string ja) => Table[zh] = (en, ja);

    private static readonly Dictionary<string, string> EnType = new()
    {
        ["folder"] = "Folder", ["world"] = "World", ["map"] = "Map", ["character"] = "Character",
        ["item"] = "Item", ["rule"] = "Rule", ["skill"] = "Skill", ["place"] = "Location",
        ["history"] = "History", ["intro"] = "Introduction", ["relation"] = "Relation", ["media"] = "Media"
    };
    private static readonly Dictionary<string, string> JaType = new()
    {
        ["folder"] = "フォルダー", ["world"] = "世界", ["map"] = "マップ", ["character"] = "キャラクター",
        ["item"] = "アイテム", ["rule"] = "ルール", ["skill"] = "スキル", ["place"] = "場所",
        ["history"] = "歴史", ["intro"] = "紹介", ["relation"] = "関係", ["media"] = "メディア"
    };

    static Loc()
    {
        // 侧栏与通用
        Add("语言", "Language", "言語");
        Add("阅读", "Reading", "読み物");
        Add("保存", "Save", "保存");
        Add("设置", "Settings", "設定");
        Add("新建", "New", "新規");
        Add("剪切", "Cut", "切り取り");
        Add("复制", "Copy", "コピー");
        Add("粘贴", "Paste", "貼り付け");
        Add("删除", "Delete", "削除");
        Add("重命名", "Rename", "名前の変更");
        Add("改 ID", "Change ID", "ID の変更");
        Add("属性 / 正文", "Properties / Body", "属性 / 本文");
        Add("返回上一层", "Back", "上の階層へ");
        Add("返回上一层（Alt + ↑）", "Back (Alt + ↑)", "上の階層へ（Alt + ↑）");
        Add("读取当前实例", "Read current", "現在を読み取る");
        Add("桌面", "Desktop", "デスクトップ");
        Add("打开", "Open", "開く");
        Add("读取", "Read", "読み取り");
        Add("媒体", "Media", "メディア");
        Add("‹　菜单", "‹  Menu", "‹　メニュー");
        Add("工具　›", "Tools  ›", "ツール　›");
        Add("尚未保存", "Not saved", "未保存");
        Add("有未保存的更改", "Unsaved changes", "未保存の変更あり");
        Add("已保存", "Saved", "保存済み");
        Add("操作未完成", "Operation failed", "操作を完了できませんでした");
        Add("打开上次的文件失败，已回到示例", "Couldn't open the last file — showing the example", "前回のファイルを開けませんでした。サンプルを表示します");
        Add("未命名.wod", "Untitled.wod", "無題.wod");
        Add("重命名　F2", "Rename　F2", "名前の変更　F2");
        Add("改 ID　Ctrl+Shift+I", "Change ID　Ctrl+Shift+I", "ID の変更　Ctrl+Shift+I");
        Add("剪切　Ctrl+X", "Cut　Ctrl+X", "切り取り　Ctrl+X");
        Add("复制　Ctrl+C", "Copy　Ctrl+C", "コピー　Ctrl+C");
        Add("删除　Delete", "Delete　Delete", "削除　Delete");
        Add("粘贴　Ctrl+V", "Paste　Ctrl+V", "貼り付け　Ctrl+V");
        Add("　|　桌面只接收文件夹 · 最多 80 个", "  |  Desktop holds folders only · up to 80", "　|　デスクトップはフォルダーのみ · 最大 80 個");
        Add("读取结果临时保留，离开此视图即清除", "Read result is temporary; leaving clears it", "読み取り結果は一時的です。ビューを離れると消えます");
        Add("编辑保留在内存中；点左侧保存才写入文件", "Edits stay in memory; click Save to write the file", "編集はメモリ内のみ。左の「保存」でファイルに書き込みます");
        Add("媒体预览；离开这一页就停止播放", "Media preview; leaving this page stops playback", "メディアのプレビュー。このページを離れると再生が止まります");
        Add("松开即把媒体导入当前文件夹", "Release to import media into this folder", "離すとこのフォルダーにメディアを取り込みます");
        Add("桌面只放文件夹：先进一个文件夹，再把媒体拖进来", "Desktop holds folders only: open a folder first, then drop media in", "デスクトップはフォルダーのみ。フォルダーを開いてからメディアをドロップしてください");
        Add("拖到图标中央移入；拖到图标边缘换位；拖到路径或「返回上一层」移出", "Drop on the icon's middle to move in, its edge to reorder, the path or Back to move out", "アイコンの中央で移動、端で並べ替え、パスまたは「上の階層へ」で外へ移動");
        Add("ID 不能为空。", "ID cannot be empty.", "ID は空にできません。");
        Add("名称不能为空。", "Name cannot be empty.", "名前は空にできません。");

        // 属性 / 正文
        Add("正文", "Body", "本文");
        Add("名称", "Name", "名前");
        Add("属性", "Type", "属性");
        Add("关系目标", "Relation target", "関係の対象");
        Add("关系说明", "Relation label", "関係の説明");
        Add("输入名称筛选", "Type to filter", "名前で絞り込み");
        Add("（未指定）", "(none)", "（未指定）");
        Add("该对象已消失", "This object no longer exists", "このオブジェクトは存在しません");
        Add("选择图片…", "Choose image…", "画像を選択…");
        Add("选择图标", "Choose icon", "アイコンを選択");
        Add("图标读取失败", "Couldn't read the icon", "アイコンを読み込めませんでした");
        Add("跟随属性", "Follow type", "属性に従う");
        Add("搜索", "Search", "検索");
        Add("图标", "Icon", "アイコン");
        Add("属性未应用", "Properties not applied", "属性を適用できませんでした");
        Add("应用并返回", "Apply and go back", "適用して戻る");
        Add("打开子实例", "Open children", "子インスタンスを開く");
        Add("读取此实例", "Read this instance", "このインスタンスを読み取る");
        Add("读取结果", "Read result", "読み取り結果");
        Add("返回工作台", "Back to workspace", "ワークスペースへ戻る");
        Add("另存为…", "Save as…", "名前を付けて保存…");
        Add("另存读取结果", "Save read result", "読み取り結果を保存");
        Add("读取结果.txt", "read-result.txt", "読み取り結果.txt");
        Add("读取结果已另存", "Read result saved", "読み取り結果を保存しました");
        Add("文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*", "Text files (*.txt)|*.txt|All files (*.*)|*.*", "テキストファイル (*.txt)|*.txt|すべてのファイル (*.*)|*.*");
        Add("图片 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件 (*.*)|*.*",
            "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|All files (*.*)|*.*",
            "画像 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|すべてのファイル (*.*)|*.*");

        // 设置页
        Add("工作文件", "Work file", "作業ファイル");
        Add("打开工作…", "Open work…", "作業を開く…");
        Add("当前工作尚未保存为文件", "This work has not been saved to a file yet", "現在の作業はまだファイルに保存されていません");
        Add("另存工作…", "Save work as…", "作業を別名で保存…");
        Add("新建工作", "New work", "新しい作業");
        Add("编辑只保存在内存中。点保存后才写入 .wod 文件。", "Edits are kept in memory only. Click Save to write the .wod file.", "編集はメモリ内のみ。保存を押すと .wod ファイルに書き込まれます。");
        Add("文件关联", "File association", "ファイルの関連付け");
        Add("已关联：双击 .wod 直接用 all wod 打开", "Linked: double-clicking .wod opens all wod", "関連付け済み：.wod をダブルクリックすると all wod で開きます");
        Add("未关联：双击 .wod 目前不会打开本程序", "Not linked: double-clicking .wod won't open this app yet", "未関連付け：.wod をダブルクリックしてもこのアプリは開きません");
        Add("关联 .wod 文件", "Associate .wod files", ".wod ファイルを関連付ける");
        Add("已关联：关联本来就指向本程序", "Linked: it already points to this app", "関連付け済み：すでにこのアプリを指しています");
        Add("关联失败：可能是系统策略限制，或程序在受保护目录里", "Association failed: policy restriction or a protected folder may be blocking it", "関連付けに失敗しました。ポリシー制限や保護されたフォルダーが原因の可能性があります");
        Add("打包", "Export", "書き出し");
        Add("把工作导出成一个文件夹：document.json 加 media 原文件，方便备份或发给别人。", "Export the work to a folder: document.json plus original media files, for backup or sharing.", "作業をフォルダーに書き出します：document.json と media の元ファイル。バックアップや共有に便利です。");
        Add("打包工程…", "Export project…", "プロジェクトを書き出す…");
        Add("选择打包到哪个文件夹（会写入 document.json 与 media 子目录）", "Choose the folder to export to (writes document.json and a media subfolder)", "書き出し先のフォルダーを選択（document.json と media サブフォルダーを書き込みます）");
        Add("给每种属性设默认图标。实例自己在「属性 / 正文 → 图标」里设过图的，以实例为准。", "Set a default icon for each type. An icon set on the instance itself (Properties / Body → Icon) takes precedence.", "種類ごとに既定のアイコンを設定します。インスタンス自身のアイコン（属性 / 本文 → アイコン）が優先されます。");
        Add("恢复默认", "Reset to default", "既定に戻す");

        // 文件对话框与提示
        Add("保存工作", "Save work", "作業を保存");
        Add("打开工作", "Open work", "作業を開く");
        Add("打开另一份工作", "open another work", "別の作業を開く");
        Add("工作已保存", "Work saved", "作業を保存しました");
        Add("保存失败", "Save failed", "保存に失敗しました");
        Add("打开失败", "Open failed", "開くことに失敗しました");
        Add("all wod 工作 (*.wod)|*.wod|所有文件 (*.*)|*.*", "all wod work (*.wod)|*.wod|All files (*.*)|*.*", "all wod 作業 (*.wod)|*.wod|すべてのファイル (*.*)|*.*");
        Add("退出", "Exit", "終了");
        Add("你还有工作未保存，是否退出", "You have unsaved work. Exit anyway?", "未保存の作業があります。終了しますか");
        Add("你还有工作未保存，是否{0}", "You have unsaved work. Continue with {0}?", "未保存の作業があります。{0}しますか");
        Add("取消", "Cancel", "キャンセル");
        Add("直接退出", "Exit without saving", "保存せず終了");
        Add("不保存并继续", "Don't save and continue", "保存せず続ける");
        Add("保存并退出", "Save and exit", "保存して終了");
        Add("保存并继续", "Save and continue", "保存して続ける");

        // 媒体
        Add("桌面只放文件夹。先进一个文件夹，再把媒体拖进来。", "Desktop holds folders only. Open a folder first, then drop media in.", "デスクトップはフォルダーのみです。フォルダーを開いてからメディアをドロップしてください。");
        Add("媒体缺失", "Media missing", "メディアが見つかりません");
        Add("这个实例引用的媒体不在工作文件里，可能是打包时漏掉了。", "The media this instance references is missing from the work file; it may have been left out during export.", "このインスタンスが参照するメディアが作業ファイルにありません。書き出し時に漏れた可能性があります。");
        Add("实际大小", "Actual size", "実際のサイズ");
        Add("适应窗口", "Fit to window", "ウィンドウに合わせる");
        Add("播放", "Play", "再生");
        Add("暂停", "Pause", "一時停止");
        Add("无法播放", "Cannot play", "再生できません");

        // 地图
        Add("选择", "Select", "選択");
        Add("半线", "Half-line", "ハーフライン");
        Add("放介绍", "Add note", "紹介を置く");
        Add("擦线", "Erase lines", "線を消す");
        Add("线色…", "Line color…", "線の色…");
        Add("亮度 %", "Brightness %", "明るさ %");
        Add("线段亮度", "Line brightness", "線の明るさ");
        Add("发光", "Glow", "発光");
        Add("背景…", "Background…", "背景…");
        Add("已选中线段    右键直接编辑形状、颜色、亮度、发光；拖到空格可移动", "Line selected    Right-click to edit shape, color, brightness, glow; drag to an empty cell to move", "線を選択中    右クリックで形・色・明るさ・発光を編集、空きマスへドラッグで移動");
        Add("1450 × 1450 格    选择线型后拖动绘制    右键格子可编辑    双击介绍进入    Ctrl + 滚轮缩放", "1450 × 1450 cells    Pick a line type and drag to draw    Right-click a cell to edit    Double-click a note to open    Ctrl + wheel to zoom", "1450 × 1450 マス    線種を選んでドラッグで描画    右クリックで編集    紹介をダブルクリックで開く    Ctrl + ホイールで拡大縮小");
        Add("按住左键擦除线段，介绍会保留", "Hold the left button to erase lines; notes stay", "左ボタンを押したまま線を消します。紹介は残ります");
        Add("单击空格放置介绍，双击介绍进入容器", "Click an empty cell to place a note; double-click a note to open it", "空きマスをクリックで紹介を配置、紹介をダブルクリックで開きます");
        Add("单击或按住左键绘制    Esc 切回选择    Shift + 滚轮横向移动", "Click or hold to draw    Esc to select    Shift + wheel to pan sideways", "クリックかドラッグで描画    Esc で選択に戻る    Shift + ホイールで横移動");
        Add("所选线段", "Selected line", "選択中の線");
        Add("画笔", "Brush", "ブラシ");
        Add("发光 开", "Glow on", "発光 オン");
        Add("发光 关", "Glow off", "発光 オフ");
        Add("选择颜色…", "Choose color…", "色を選択…");
        Add("清除", "Clear", "クリア");
        Add("选择线段图标", "Choose line icon", "線のアイコンを選択");
        Add("可留空：留空时读取按形状或「图片」显示", "Optional — when empty, Read shows the shape or “Image”", "空欄可：空欄の場合、読み取りでは形または「画像」と表示");
        Add("形状", "Shape", "形");
        Add("颜色", "Color", "色");
        Add("确定", "OK", "OK");
        Add("删除线段", "Delete line", "線を削除");
        Add("线段属性…", "Line properties…", "線の属性…");
        Add("属性 / 正文…", "Properties / Body…", "属性 / 本文…");
        Add("在这里放介绍", "Place a note here", "ここに紹介を置く");
        Add("地图背景…", "Map background…", "マップの背景…");
        Add("地图属性 / 正文…", "Map properties / body…", "マップの属性 / 本文…");
        Add("这个位置已有线段，请选空格。", "There is already a line here; pick an empty cell.", "この位置には線があります。空きマスを選んでください。");
        Add("该格已被占用，原位置保留。", "That cell is taken; the original position is kept.", "そのマスは使用中です。元の位置を保持します。");
        Add("地图", "Map", "マップ");
        Add("地图网格", "Map grid", "マップのグリッド");

        // 地图线型名称（MapCanvas.Shapes 的显示文字）
        Add("─  横线", "─  Horizontal", "─  横線");
        Add("│  竖线", "│  Vertical", "│  縦線");
        Add("╱  右斜线", "╱  Right diagonal", "╱  右斜め線");
        Add("╲  左斜线", "╲  Left diagonal", "╲  左斜め線");
        Add("╴  左半线", "╴  Left half", "╴  左半分");
        Add("╶  右半线", "╶  Right half", "╶  右半分");
        Add("╵  上半线", "╵  Top half", "╵  上半分");
        Add("╷  下半线", "╷  Bottom half", "╷  下半分");
        Add("↖  左上半线", "↖  Top-left", "↖  左上");
        Add("↗  右上半线", "↗  Top-right", "↗  右上");
        Add("↙  左下半线", "↙  Bottom-left", "↙  左下");
        Add("↘  右下半线", "↘  Bottom-right", "↘  右下");

        // 数据层的提示
        Add("ID 必须是文字或整数。", "ID must be text or an integer.", "ID は文字列か整数である必要があります。");
        Add("地图线段或背景数据无效。", "Map line or background data is invalid.", "マップの線または背景データが無効です。");
        Add("地图中的介绍位置无效或重叠。", "A note in the map has an invalid or overlapping cell.", "マップ内の紹介の位置が無効か重複しています。");
        Add("目标容器已消失。", "The destination container no longer exists.", "移動先のコンテナは存在しません。");
        Add("桌面只能放文件夹。", "Only folders can go on the desktop.", "デスクトップにはフォルダーのみ置けます。");
        Add("桌面最多放 80 个文件夹。", "The desktop can hold at most 80 folders.", "デスクトップには最大 80 個のフォルダーまでです。");
        Add("地图上只能放线段和介绍。", "A map can only contain lines and notes.", "マップには線と紹介のみ置けます。");
        Add("地图已满。", "The map is full.", "マップがいっぱいです。");
        Add("不能把实例移入它自己或它的子实例。", "An instance cannot be moved into itself or its children.", "インスタンスを自分自身や子インスタンスへは移動できません。");
        Add("请在地图范围内选择空格。", "Pick an empty cell inside the map.", "マップ内の空きマスを選んでください。");
        Add("未知的实例属性。", "Unknown instance type.", "不明なインスタンス属性です。");
        Add("新建文件夹", "New folder", "新しいフォルダー");
        Add("这个 ID 已被使用。", "This ID is already in use.", "この ID は既に使われています。");
        Add("这个 ID 已被已删除对象的引用占用。", "This ID is used by a reference to a deleted object.", "この ID は削除済みオブジェクトへの参照に使われています。");
        Add("无法打开这个版本的工作文件。", "This work file version cannot be opened.", "このバージョンの作業ファイルは開けません。");
        Add("桌面数据不符合文件夹规则。", "Desktop data does not follow the folder rules.", "デスクトップのデータがフォルダーの規則に合いません。");
        Add("实例嵌套超过 100 层。", "Instance nesting exceeds 100 levels.", "インスタンスの入れ子が 100 層を超えています。");
        Add("工作文件含有空属性或重复 ID。", "The work file contains an empty type or duplicate IDs.", "作業ファイルに空の属性または重複した ID があります。");
        Add("地图缺少网格数据。", "The map is missing its grid data.", "マップにグリッドデータがありません。");
        Add("all wod 工作文件", "all wod work file", "all wod 作業ファイル");

        // 使用说明 / 地图 / 创作者留言
        Add("使用说明", "Getting started", "使い方");
        Add("创作者留言", "Creators' note", "制作者からのメッセージ");
        Add("在文件夹内新建地图，双击进入。横竖各 1450 格，每格放一段线或一份介绍。\n\n选线型后单击或拖动绘制。半线从格心连到边或角。切回「选择」后点线段，再调线色、亮度或发光，只改变选中格。背景颜色对整张地图生效。\n\n选「介绍」后点空格放置。双击介绍进入普通容器，在「属性 / 正文」中编辑。按 Alt + ↑ 返回原处。\n\n选择模式下拖动可移到空格，Delete 删除所选对象。橡皮只擦线。滚轮上下滚动，Shift + 滚轮左右移动，Ctrl + 滚轮缩放。按 Esc 回到选择模式。Ctrl + S 保存整份工作。",
            "Create a map inside a folder and double-click to enter. It has 1450 × 1450 cells; each cell holds a line or a note.\n\nPick a line type, then click or drag to draw. Half-lines run from the cell centre to an edge or corner. Switch back to Select, click a line, then adjust color, brightness or glow — only the selected cell changes. The background color applies to the whole map.\n\nPick “note” and click an empty cell to place one. Double-click a note to open it as a normal container and edit it in Properties / Body. Alt + ↑ returns to where you came from.\n\nIn Select mode, drag to an empty cell to move; Delete removes the selection. The eraser removes lines only. Wheel scrolls up/down, Shift + wheel left/right, Ctrl + wheel zooms. Esc returns to Select. Ctrl + S saves the whole work.",
            "フォルダー内でマップを作成し、ダブルクリックで開きます。縦横 1450 マス、1 マスに線 1 本または紹介 1 つ。\n\n線種を選んでクリックまたはドラッグで描画。ハーフラインはマスの中心から辺または角へ。選択に戻って線をクリックすると、色・明るさ・発光を調整でき、選んだマスだけが変わります。背景色はマップ全体に効きます。\n\n「紹介を置く」を選んで空きマスをクリック。紹介をダブルクリックで通常のコンテナとして開き、「属性 / 本文」で編集します。Alt + ↑ で元の場所へ。\n\n選択モードではドラッグで空きマスへ移動、Delete で選択を削除。消しゴムは線だけを消します。ホイールで上下、Shift + ホイールで左右、Ctrl + ホイールで拡大縮小。Esc で選択モードへ。Ctrl + S で作業全体を保存。");
        Add("本软件由ailis与ailibuhuishuohua开发制作，希望你们喜欢。\n\nX账号：https://x.com/ailibuhuishuo\nPixiv：https://www.pixiv.net/users/125105530\n\n本软件完全免费。",
            "This software was developed by ailis and ailibuhuishuohua — hope you like it.\n\nX: https://x.com/ailibuhuishuo\nPixiv: https://www.pixiv.net/users/125105530\n\nThis software is completely free.",
            "本ソフトは ailis と ailibuhuishuohua が制作しました。気に入っていただけると嬉しいです。\n\nX：https://x.com/ailibuhuishuo\nPixiv：https://www.pixiv.net/users/125105530\n\n本ソフトは完全無料です。");
        Add("打开与浏览\n\n桌面只放文件夹，最多 10 × 8 个。双击进入实例，顶部路径标出当前位置；点路径或右侧「返回上一层」回到上层。\n\n启动时自动打开上次保存或打开的工作文件。没有记录、或那个文件被移走删掉时，从示例开始。\n\n新建与编辑\n\n在工作台空白处右键，或点工具栏「新建」。进入文件夹后，可以创建世界、角色、物品、规则、技能、地点、历史、介绍和关系。每种实例都能继续放入子实例。\n\n选中实例，点「属性 / 正文」编辑名称、ID、属性和正文。关系可以指定目标实例与关系说明。介绍与关系双击后直接编辑；点「打开子实例」浏览它们下面的内容。\n\n名称可以重复。ID 必须唯一，可以是英文、中文、数字、罗马数字或日文；修改 ID 后，关系会同步跟随。引用对象删除后，原位置显示「该对象已消失」。\n\n选择与整理\n\nCtrl 点选加选，Shift 点选连选，拖动空白处框选。复制、剪切、粘贴和删除对整组选中实例生效。\n\n拖到图标中央移入实例，拖到图标上方或下方边缘换位；拖到顶部路径或右侧「返回上一层」移出。剪切保留 ID；复制会为整棵子树生成新 ID，树内关系一起更新。\n\n删除会同时删除全部子实例，没有撤销。\n\n媒体与图标\n\n把视频、音频、图片直接拖进当前打开的文件夹，就会导入成媒体实例；文件字节存在工作文件里，换电脑、换目录都不会丢。桌面只放文件夹，要导入媒体请先进入一个文件夹。\n\n双击媒体实例打开预览页：图片显示大图，可以切换「实际大小」；音频和视频用内置播放器，有播放/暂停、进度、音量和时间。离开预览页就停止播放。\n\n图标分两层：属性 / 正文页里的「图标」改的是这一个实例；设置页「图标」里改的是这一属性的默认图标，对之后新建的实例生效，没单独设图的实例也跟着变。\n\n搜索关系目标\n\n关系目标的候选列表下方有搜索框，属性为「关系」时才可用。输入即时重排候选：先原文匹配，再读音匹配，最后是没有匹配的；同一类里按首次出现的位置，位置相同保持原顺序。\n\n搜索只改变显示顺序，候选项一个不少，名称和 ID 都不动；已选中的目标按 ID 保留，不会被自动换成排序后的第一项；清空搜索框立刻恢复原顺序。搜索词不写入文件，也不产生未保存标记。\n\n读音匹配覆盖中文拼音、各语言文字的转写，以及日文读音：山田 可以用 yamada 找到，東京 用 toukyou，Кирилл 用 kirill，한글 用 hangeul。\n\n读取\n\n选中实例点右侧「读取当前实例」，未选中时读取当前打开的实例。每行一个实例，两个空格表示一层，ID 放在名称后的括号里。结果临时保留，离开读取视图即清除；点「另存为」可写入任意扩展名的文件。\n\n保存与文件\n\n点左侧「保存」或按 Ctrl+S。首次选择位置，之后覆盖同一文件。标题里的 * 表示尚有工作未保存。\n\n工作文件是 .wod，本质是一个 zip：里面放 document.json（就是原来的 JSON）和 media 下的媒体原文件。用解压软件能直接看到，也能单独取出素材。旧版纯 JSON 的 .wod 仍然能打开，下次保存时自动升级成容器。\n\n设置页的「打包工程…」会把 document.json 与 media 原样导到一个文件夹，方便备份或发给别人。\n\n首次保存时会把 .wod 关联到本程序，之后双击工作文件就用 all wod 打开；关联只写在当前用户下，不需要管理员权限，设置页里有手动修复按钮。\n\n没有自动保存和撤销。未保存便退出，本次编辑消失。误删后尚未保存，可以退出并重新打开上次保存的文件。\n\n快捷键\n\nF2：重命名\nCtrl+Shift+I：改 ID\nCtrl+Shift+N：新建文件夹\nCtrl+A：全选\nCtrl+C / X / V：复制 / 剪切 / 粘贴\nDelete：删除\nBackspace 或 Alt+↑：返回上一层\nCtrl+S：保存\nCtrl+O：打开工作\nEscape：取消剪切标记",
            "Opening and browsing\n\nThe desktop holds folders only, at most 10 × 8. Double-click to enter an instance; the path at the top shows where you are; click a path segment or Back on the right to go up.\n\nThe last saved or opened work file is opened at startup. If there is no record, or the file was moved or deleted, the example is shown.\n\nNew and edit\n\nRight-click empty space on the desk or click New in the toolbar. Inside a folder you can create worlds, characters, items, rules, skills, places, histories, introductions and relations. Every instance can hold child instances.\n\nSelect an instance and click Properties / Body to edit name, ID, type and body. A relation can name a target instance and a relation label. Introductions and relations open the editor on double-click; click Open children to browse what is inside.\n\nNames may repeat. IDs must be unique and may be English, Chinese, digits, Roman numerals or Japanese; changing an ID updates relations automatically. When the referenced object is deleted, the place shows “This object no longer exists”.\n\nSelect and organize\n\nCtrl-click to add, Shift-click for a range, drag on empty space for a box. Copy, cut, paste and delete apply to the whole selection.\n\nDrop on an icon to move an instance inside, on its top or bottom edge to reorder; drop on the top path or Back on the right to move out. Cut keeps IDs; copy allocates new IDs for the whole subtree and rewires relations inside it.\n\nDelete removes all child instances too, with no undo.\n\nMedia and icons\n\nDrop video, audio or images into the open folder to import them as media instances; the file bytes are stored in the work file, so they survive moving computers or directories. The desktop holds folders only — open a folder before importing media.\n\nDouble-click a media instance to preview: images show large and can toggle Actual size; audio and video use the built-in player with play/pause, seek, volume and time. Playback stops when you leave the preview page.\n\nIcons come in two layers: Icon on Properties / Body changes this instance only; Icon in Settings sets the default for the type, applies to new instances and to instances without their own icon.\n\nSearching relation targets\n\nThe search box sits below the target list and works only for relations. Typing reorders candidates instantly: original text match first, then reading match, then no match; within a category by first position, stable otherwise.\n\nSearch only changes display order: no candidate is lost, names and IDs stay put; the selected target is kept by ID and is never replaced by the first sorted one; clearing the box restores the original order. The search term is not written to the file and does not mark the work as unsaved.\n\nReading matches cover Chinese pinyin, transliterations of many scripts, and Japanese readings: 山田 is found with yamada, 東京 with toukyou, Кирилл with kirill, 한글 with hangeul.\n\nRead\n\nSelect an instance and click Read current on the right; with no selection the current instance is read. One instance per line, two spaces per level, ID in parentheses after the name. The result is temporary and clears when you leave the read view; click Save as to write it to any file name.\n\nSave and files\n\nClick Save on the left or press Ctrl+S. Choose a location the first time, then overwrite the same file. The * in the title means unsaved changes.\n\nA .wod work file is a zip: document.json (the original JSON) plus original media files under media/. Unzip tools can open it and extract assets. Old plain-JSON .wod files still open and are upgraded to the container on the next save.\n\nExport project… in Settings copies document.json and media as-is into a folder, handy for backup or sharing.\n\nOn first save .wod is associated with this program, so double-clicking a work file opens all wod; the association is per-user and needs no administrator rights, and Settings has a manual repair button.\n\nThere is no autosave and no undo. Quit without saving and this session's edits are lost. If you deleted something by mistake and have not saved, quit and reopen the last saved file.\n\nShortcuts\n\nF2: rename\nCtrl+Shift+I: change ID\nCtrl+Shift+N: new folder\nCtrl+A: select all\nCtrl+C / X / V: copy / cut / paste\nDelete: delete\nBackspace or Alt+↑: go up\nCtrl+S: save\nCtrl+O: open work\nEscape: cancel cut marking",
            "開く・見る\n\nデスクトップにはフォルダーのみ置けます（最大 10 × 8 個）。インスタンスをダブルクリックで開き、上部のパスに現在地が出ます。パスをクリックするか右の「上の階層へ」で上に戻ります。\n\n起動時は前回保存／開いた作業ファイルを開きます。記録がない、またはファイルが移動・削除された場合はサンプルを表示します。\n\n作成と編集\n\nデスクトップの空き場所を右クリックするか、ツールバーの「新規」を押します。フォルダー内では世界・キャラクター・アイテム・ルール・スキル・場所・歴史・紹介・関係を作成できます。どのインスタンスにも子インスタンスを入れられます。\n\nインスタンスを選び「属性 / 本文」で名前・ID・属性・本文を編集します。関係は対象インスタンスと関係の説明を指定できます。紹介と関係はダブルクリックで直接編集、子インスタンスを開くで中身を閲覧します。\n\n名前は重複可。ID は一意である必要があり、英字・漢字・数字・ローマ数字・日本語が使えます。ID を変えると関係も追従します。参照先が削除されると、その場所に「このオブジェクトは存在しません」と表示されます。\n\n選択と整理\n\nCtrl クリックで追加、Shift クリックで範囲、空白をドラッグで矩形選択。コピー・切り取り・貼り付け・削除は選択全体に効きます。\n\nアイコンの中央にドロップで中へ移動、上端または下端にドロップで並べ替え、上部のパスまたは右の「上の階層へ」にドロップで外へ移動します。切り取りは ID を保ち、コピーはサブツリー全体に新しい ID を振り、ツリー内の関係も更新します。\n\n削除は子インスタンスもすべて消え、取り消しはありません。\n\nメディアとアイコン\n\n動画・音声・画像を開いているフォルダーにドロップするとメディアインスタンスとして取り込まれ、ファイルのバイトは作業ファイルに保存されるので、別のパソコンやフォルダーへ移動しても失われません。デスクトップにはフォルダーのみ置けるので、メディアはフォルダーに入ってからドロップしてください。\n\nメディアをダブルクリックでプレビュー。画像は大きく表示され「実際のサイズ」を切替可能。音声と動画は内蔵プレーヤーで再生／一時停止・シーク・音量・時間があります。プレビューを離れると再生は止まります。\n\nアイコンは二層：属性 / 本文のアイコンはそのインスタンスのみ、設定のアイコンはその属性の既定で、新規作成と個別アイコン未設定のインスタンスに効きます。\n\n関係対象の検索\n\n関係対象の候補の下に検索欄があり、属性が「関係」のときだけ使えます。入力すると候補が即座に並び替え：原文一致 → 読み一致 → 不一致。同じ分類内は初出位置順、同位置は元の順のまま。\n\n検索は表示順だけを変え、候補は減らず、名前と ID も変わりません。選択中の対象は ID で保たれ、並び替え後の先頭に自動で置き換わりません。検索欄を空にすると元の順に戻ります。検索語はファイルに書かれず、未保存の印も付きません。\n\n読み一致は中国語のピンイン、各文字の転写、日本語の読みをカバー：山田 は yamada、東京 は toukyou、Кирилл は kirill、한글 は hangeul で見つかります。\n\n読み取り\n\nインスタンスを選んで右の「現在を読み取る」、未選択なら現在のインスタンスを読み取ります。1 行に 1 インスタンス、スペース 2 個で 1 階層、ID は名前の後の括弧内。結果は一時的で、読み取り画面を離れると消えます。「名前を付けて保存」で任意の拡張子のファイルに書き込めます。\n\n保存とファイル\n\n左の「保存」または Ctrl+S。初回は場所を選び、以後は同じファイルに上書きします。タイトルの * は未保存の変更があります。\n\n.wod 作業ファイルは zip：中に document.json（元の JSON）と media 下のメディア元ファイル。解凍ソフトでそのまま見られ、素材だけ取り出すこともできます。旧版の純 JSON の .wod も開け、次回保存時に自動でコンテナに移行します。\n\n設定の「プロジェクトを書き出す…」は document.json と media をそのままフォルダーへ書き出し、バックアップや共有に便利です。\n\n初回保存時に .wod をこのアプリに関連付け、以後は作業ファイルをダブルクリックすると all wod で開きます。関連付けは現在のユーザーのみ、管理者権限不要。設定に手動修復ボタンがあります。\n\nオートセーブと取り消しはありません。未保存のまま終了すると今回の編集は消えます。誤って消してまだ保存していない場合は、終了して前回保存したファイルを開き直せます。\n\nショートカット\n\nF2：名前の変更\nCtrl+Shift+I：ID の変更\nCtrl+Shift+N：新しいフォルダー\nCtrl+A：すべて選択\nCtrl+C / X / V：コピー / 切り取り / 貼り付け\nDelete：削除\nBackspace または Alt+↑：上の階層へ\nCtrl+S：保存\nCtrl+O：作業を開く\nEscape：切り取り表示を解除");
        // 带占位符的句子
        Add("指向：{0}", "Points to: {0}", "参照先：{0}");
        Add("媒体：{0}", "Media: {0}", "メディア：{0}");
        Add("{0} 个实例", "{0} items", "{0} 個のインスタンス");
        Add("　|　已选中 {0} 个", "  |  {0} selected", "　|　{0} 個選択中");
        Add("　|　{0} · ID：{1}", "  |  {0} · ID: {1}", "　|　{0} · ID：{1}");
        Add("ID：{0}", "ID: {0}", "ID：{0}");
        Add("该对象已消失（{0}）", "This object no longer exists ({0})", "このオブジェクトは存在しません（{0}）");
        Add("属性 / 正文 — {0}", "Properties / Body — {0}", "属性 / 本文 — {0}");
        Add("已打包到 {0}（媒体 {1} 个）", "Exported to {0} ({1} media files)", "{0} に書き出しました（メディア {1} 件）");
        Add("选择「{0}」的图标", "Choose an icon for “{0}”", "「{0}」のアイコンを選択");
        Add("已导入 {0} 个媒体文件", "Imported {0} media file(s)", "{0} 個のメディアファイルを取り込みました");
        Add("{0}（{1}）    双击进入容器，右键可编辑属性 / 正文", "{0} ({1})    Double-click to enter; right-click to edit properties / body", "{0}（{1}）    ダブルクリックで中へ、右クリックで属性 / 本文を編集");
        Add("线段属性 — {0}", "Line properties — {0}", "線の属性 — {0}");
        Add("列 {0}   行 {1}", "Column {0}   Row {1}", "列 {0}   行 {1}");
    }

    public static string T(string zh) => Current switch
    {
        Lang.En => Table.TryGetValue(zh, out var e) ? e.En : zh,
        Lang.Ja => Table.TryGetValue(zh, out var e) ? e.Ja : zh,
        _ => zh
    };

    public static string F(string zh, params object?[] args) => string.Format(CultureInfo.InvariantCulture, T(zh), args);

    public static string TypeName(string type) => Current switch
    {
        Lang.En => EnType.TryGetValue(type, out var e) ? e : type,
        Lang.Ja => JaType.TryGetValue(type, out var j) ? j : type,
        _ => WodDocument.TypeName(type)
    };

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "all wod", "language.txt");

    public static void Load()
    {
        try
        {
            Current = File.ReadAllText(FilePath).Trim() switch { "en" => Lang.En, "ja" => Lang.Ja, _ => Lang.Zh };
        }
        catch { Current = Lang.Zh; }
    }

    public static void Set(Lang lang, bool persist = true)
    {
        if (lang == Current) return;
        Current = lang;
        if (!persist) { Changed?.Invoke(); return; }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, lang switch { Lang.En => "en", Lang.Ja => "ja", _ => "zh" });
        }
        catch { /* 记不住语言不影响这次切换 */ }
        Changed?.Invoke();
    }
}
