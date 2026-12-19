# -*- coding: utf-8 -*-
"""生成 all wod 软件定义文档 (.docx)"""

from docx import Document
from docx.shared import Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

CN_FONT = "微软雅黑"
EN_FONT = "Segoe UI"

doc = Document()


def cn(run):
    """给 run 指定中文字体，避免中文回退成宋体"""
    run.font.name = EN_FONT
    rPr = run._element.get_or_add_rPr()
    rFonts = rPr.get_or_add_rFonts()
    rFonts.set(qn("w:eastAsia"), CN_FONT)
    return run


def cn_style(style):
    style.font.name = EN_FONT
    el = style.element
    rPr = el.get_or_add_rPr()
    rFonts = rPr.get_or_add_rFonts()
    rFonts.set(qn("w:eastAsia"), CN_FONT)


# ---------- 全局样式 ----------
normal = doc.styles["Normal"]
cn_style(normal)
normal.font.size = Pt(10.5)
normal.paragraph_format.space_after = Pt(6)
normal.paragraph_format.line_spacing = 1.35

for name, size in (("Heading 1", 15), ("Heading 2", 12)):
    st = doc.styles[name]
    cn_style(st)
    st.font.size = Pt(size)
    st.font.bold = True
    st.font.color.rgb = RGBColor(0x1F, 0x1F, 0x1F)
    st.paragraph_format.space_before = Pt(14 if name == "Heading 1" else 10)
    st.paragraph_format.space_after = Pt(6)

for section in doc.sections:
    section.left_margin = Pt(66)
    section.right_margin = Pt(66)
    section.top_margin = Pt(60)
    section.bottom_margin = Pt(60)


def title(text, sub=None):
    p = doc.add_paragraph()
    r = cn(p.add_run(text))
    r.font.size = Pt(26)
    r.font.bold = True
    p.paragraph_format.space_after = Pt(2)
    if sub:
        q = doc.add_paragraph()
        rr = cn(q.add_run(sub))
        rr.font.size = Pt(10)
        rr.font.color.rgb = RGBColor(0x77, 0x77, 0x77)
        q.paragraph_format.space_after = Pt(14)


def para(text, bold_prefix=None):
    p = doc.add_paragraph()
    if bold_prefix:
        cn(p.add_run(bold_prefix)).font.bold = True
    cn(p.add_run(text))
    return p


def bullet(text, bold_prefix=None):
    p = doc.add_paragraph(style="List Bullet")
    p.paragraph_format.space_after = Pt(3)
    if bold_prefix:
        cn(p.add_run(bold_prefix)).font.bold = True
    cn(p.add_run(text))
    return p


def table(headers, rows, widths):
    t = doc.add_table(rows=1, cols=len(headers))
    t.style = "Table Grid"
    t.alignment = WD_TABLE_ALIGNMENT.LEFT
    t.autofit = False
    for cell, h in zip(t.rows[0].cells, headers):
        cn(cell.paragraphs[0].add_run(h)).font.bold = True
    for row in rows:
        cells = t.add_row().cells
        for cell, val in zip(cells, row):
            p = cell.paragraphs[0]
            p.paragraph_format.space_after = Pt(2)
            cn(p.add_run(val))
    for row in t.rows:
        for cell, w in zip(row.cells, widths):
            cell.width = Pt(w)
        trPr = row._tr.get_or_add_trPr()
        trPr.append(OxmlElement("w:cantSplit"))
    t.rows[0]._tr.get_or_add_trPr().append(OxmlElement("w:tblHeader"))
    gap = doc.add_paragraph()
    gap.paragraph_format.space_after = Pt(0)
    gap.paragraph_format.space_before = Pt(0)
    return t


def mono(text, keep_next=True):
    """等宽字体行，用于展示文件结构"""
    p = doc.add_paragraph()
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.left_indent = Pt(18)
    p.paragraph_format.keep_together = True
    p.paragraph_format.keep_with_next = keep_next
    r = p.add_run(text)
    r.font.name = "Consolas"
    r.font.size = Pt(8.5)
    r._element.get_or_add_rPr().get_or_add_rFonts().set(qn("w:eastAsia"), CN_FONT)
    return p


# ================= 正文 =================
title("all wod", "软件定义  ·  版本 1.1.0")
doc.add_heading("1  定位", level=1)
para("用于创建角色与世界的软件。所有内容以「实例」为单位组织，实例可以一层套一层，点进容器就能编辑里面的东西。")

doc.add_heading("2  启动", level=1)
para("双击后只弹一次软件名 all wod，弹完自动隐藏。没有欢迎页、没有功能介绍、没有产品展示区。")

doc.add_heading("3  界面", level=1)
table(
    ["位置", "内容"],
    [
        ["左侧折叠栏", "设置 / 保存（保存当前工作）/ 阅读（创作者留言、使用说明）"],
        ["中间工作台", "一个视图，进哪个容器就显示哪个容器的内容，顶部路径栏标出当前位置"],
        ["右侧折叠栏", "工具：返回上一层、读取当前实例"],
    ],
    [110, 330],
)
para("工作台像 Windows 资源管理器：同一时间只有一个视图，视图本身不是窗口，没有浮动窗口、没有多开、没有叠放。打开一个文件夹，视图换成它里面的内容；点「返回上一层」，退回父容器。")
para("程序主窗口是普通的 Windows 窗口：能最小化到任务栏，也能最大化、拖动和改变大小。最小化只影响窗口本身，不改变当前所在的层级，也不影响未保存的编辑。")
para("主页面按 Windows 桌面布局排。初始桌面上只有一个文件夹，摆在左上角，图标用 Windows 文件夹样式，图标吸附到网格。")
para("桌面上只能新建文件夹，别的实例属性挂不上来；要建世界、角色、地点这些东西，先进一个文件夹。", bold_prefix="桌面规则：")
para("横向最多 10 个，竖向最多 8 个，共 80 个文件夹上限。摆满后不再新建。", bold_prefix="桌面容量：")
para("包括初始那个文件夹。删除时连它里面的所有东西一起删掉，不逐层询问。", bold_prefix="桌面文件夹可删：")

doc.add_heading("4  数据模型", level=1)

doc.add_heading("4.1  实例类型", level=2)
bullet("文件夹、世界", bold_prefix="容器：")
bullet("角色、物品、规则、技能、地点、历史", bold_prefix="世界内的内容：")
bullet("介绍、关系，以及继续往下新建的任何实例（角色底下可以再挂角色）", bold_prefix="角色下的内容：")
para("文件夹可以建文件夹，文件夹里可以建世界；世界是容器，点进去编辑；世界里的实例还能继续往下挂子实例。世界在界面上就是一个文件夹，图标一样，只是属性写的是世界。")
para("桌面是最外一层容器，只接收文件夹；世界、角色、物品、规则、技能、地点、历史这些属性，只在文件夹或容器内部新建。", bold_prefix="层级规则：")

doc.add_heading("4.2  ID 与名称", level=2)
bullet("每个实例有一个 ID，ID 是身份。所有引用存的是 ID。")
bullet("ID 是任意文字：英文、中文、数字、罗马数字、日文都行。")
bullet("默认自动生成一个顺序数字。")
bullet("ID 用户可以自己编辑。")
bullet("改 ID 时，指向它的引用跟着一起改，不会因为改名变成「该对象已消失」。")
bullet("改 ID 撞车时拒绝并提示。")
bullet("名称只是显示标签，可以重名，可以随时改。")

doc.add_heading("4.3  顺序", level=2)
para("容器里每个实例带位置序号，序号属于它在容器里的位置。拖动图标只改序号，不改内容、不改 ID、不断引用。读取按序号走。")

doc.add_heading("4.4  引用与删除", level=2)
bullet("引用指向实例本体（ID）。")
bullet("真删除时，引用处原地留占位，显示「该对象已消失」，位置不塌缩。")
bullet("剪切是搬移，ID 不变，引用照旧指向它。")
bullet("复制带上下面的整串子实例，复制出来的整棵树都是新 ID；树内引用重建，指向树外的引用仍指向原对象。")
bullet("删除文件夹时级联：里面所有实例一起删，所有指向它们的引用都显示「该对象已消失」。")

doc.add_heading("4.5  多选", level=2)
para("照 Windows 资源管理器的做法：Ctrl 点单个加选，Shift 点连选，空白处框选。选中一组之后，拖、复制、剪切、粘贴、删除都按整组走。批量拖动时组内相对顺序保持不变。")

doc.add_heading("5  操作", level=1)
table(
    ["操作", "行为"],
    [
        ["新建", "在当前打开的容器里建，落在队尾"],
        ["重命名 / 改 ID", "就地编辑"],
        ["拖拽换位", "同容器内上下拖，自动重排序号"],
        ["拖拽跨容器", "搬进另一个容器，ID 不变"],
        ["多选", "Ctrl 加选、Shift 连选、框选，整组操作"],
        ["复制 / 剪切 / 粘贴", "实例级，可跨容器；粘贴落在目标容器队尾"],
        ["删除", "真删，级联子实例，引用处留「该对象已消失」"],
        ["返回上一层", "回到当前对象的父容器"],
    ],
    [130, 310],
)

doc.add_heading("6  读取", level=1)
para("选中对象点「读取」，生成一段字符串，不是文件。")
para("每个实例一行，写成「名称（ID）」，用两个空格缩进表示层级；带正文的实例在自己那行后面接冒号接内容。逐层往下摊开，顺序跟容器里摆的顺序一致。", bold_prefix="格式：")
para("角色 A 底下挂着角色 C，角色 C 底下挂着「吃饭」，读角色 A 出来是：")
mono("角色A（1）", keep_next=True)
mono("  角色C（7）", keep_next=True)
mono("    吃饭（8）", keep_next=True)
mono("")
para("读世界也是一样，从世界本身开始往下摊。")
para("这份字符串只生成一份，临时存在。用户可以「另存为」到任意位置、任意格式。不另存就去做别的、或者退出软件，字符串自动销毁，不留残留。")

doc.add_heading("7  首次打开看到的示例内容", level=1)
para("桌面左上角有一个文件夹。点开它，里面挂着世界；点开世界，里面挂着四个实例：")
bullet("文件夹本身，名称随便，图标就是 Windows 文件夹", bold_prefix="第一层：")
bullet("名称「初始世界」，属性是世界", bold_prefix="第二层：")
bullet("角色 A、角色 B、地点、历史", bold_prefix="第三层：")
bullet("介绍（内容：这是角色 A）、关系（角色 A ↔ 角色 A：本人）、关系（角色 A ↔ 角色 B：敌人）", bold_prefix="角色 A 下：")
bullet("完全空白", bold_prefix="角色 B：")
bullet("一个叫「初始世界」的地点", bold_prefix="地点：")
bullet("完全空白", bold_prefix="历史：")

doc.add_heading("8  默认处理", level=1)
para("删掉初始文件夹后，桌面仍可新建文件夹，不受影响。", bold_prefix="1. ")
para("桌面满 80 个时，「新建文件夹」变灰不可点。", bold_prefix="2. ")
para("读取字符串里 ID 跟在名称后面的括号里，形如「角色A（1）」。", bold_prefix="3. ")

doc.add_heading("9  保存与生命周期", level=1)
para("编辑期间全程在内存里，磁盘一个字节都不写。这是设计，不是缺陷。")
para("点「保存」把当前进行的全部工作整份写入。第一次保存走「另存为」，默认文件名「未命名.wod」，默认位置「文档\\all wod\\」；之后点保存直接覆盖这一个文件，不再询问。", bold_prefix="保存：")
para("没有任何自动保存。没点保存就关闭、断电、或者软件崩了，这次的全部编辑一起消失，不恢复、不留临时文件。", bold_prefix="不自动保存：")
para("标题栏在文件名后带 * ；有 * 时退出软件，弹「你还有工作未保存，是否退出」，给三个按钮：保存并退出、直接退出、取消。", bold_prefix="未保存标记：")
para("没有撤销。所有实例都可以删除，删除即真删，删文件夹连带整棵子树，均不可撤回。", bold_prefix="没有撤销：")
para("删错了就一个字都别保存，直接退出软件；磁盘上还是上次保存的那一版，删掉的东西原样都在。保存过之后才叫真没了。", bold_prefix="误删的补救：")
para("启动时自动打开上次保存或打开的那个工作文件，不再从示例开始。记录放在用户目录的 all wod 文件夹里，只记路径，文件被移走或删除时自动回到示例。", bold_prefix="重新打开：")
para("一份工作对应一个磁盘文件，文件在哪儿、长了什么样，见第 10 节。")

doc.add_heading("10  数据存放", level=1)
para("四种存法的取舍：")
table(
    ["方案", "一份工作是什么", "好处", "代价"],
    [
        ["单个容器文件（zip）", "一个 .wod：document.json + media/", "树可读、素材可取、可复制、可放网盘", "每次整份重写，库大了会卡；写一半断电会坏文件"],
        ["目录树 + 每实例一文件", "一个文件夹，每个实例一个 meta.json", "天然增量，坏只坏一处", "文件数爆炸；换序要改父文件；跨容器搬移容易撕破"],
        ["SQLite 单文件", "一个 .wod（SQLite 格式）", "保存是一次事务，断电不留半截；查引用快；库大也稳", "不是文本，Git 看不出改动；改结构要做迁移"],
        ["浏览器本地存储", "无文件", "零管理", "清缓存就没，与「不保存就消失」叠加风险翻倍"],
    ],
    [95, 120, 115, 110],
)
para("采用单文件容器，扩展名 .wod，本质是 zip。一份工作就是一个文件：")
mono("all.wod", keep_next=True)
mono("  document.json      整棵树", keep_next=True)
mono("  media/              导入的视频、音频、图片原文件", keep_next=False)
para("图片和文本随时能拿出来：任一解压软件都能打开，document.json 就是可读 JSON。媒体作为原始字节存放，不做转码。", bold_prefix="里面有什么：")
para("保存时先写同目录下的临时文件，写完再整体替换原文件；中途断电或出错，原文件一个字节都不动，不会存成半截。媒体只保存仍被实例引用的条目，删掉实例后再保存，对应媒体也一起消失。", bold_prefix="防写坏：")
para("旧版纯 JSON 的 .wod 仍然能打开，下次保存时自动升级成容器；读取功能只输出 document.json 的内容，不含媒体字节。", bold_prefix="兼容：")
para("整棵树的顺序靠数组本身，不设排序字段；每个节点带 id、type、name、icon、media，引用只记目标 id，目标找不到就显示「该对象已消失」；文件头带 version 与 nextId，加字段不需要迁移，nextId 只增不减，保证新 id 不撞车。", bold_prefix="节点字段：")
mono("{")
mono('  "version": 1,')
mono('  "nextId": 6,')
mono('  "typeIcons": { "folder": "<PNG base64>" },')
mono('  "tree": [')
mono('    { "id": 1, "type": "folder", "name": "文件夹", "icon": "<PNG base64>", "children": [')
mono('      { "id": 2, "type": "world", "name": "初始世界", "children": [')
mono('        { "id": 3, "type": "character", "name": "角色A", "children": [')
mono('          { "id": 4, "type": "intro", "name": "介绍", "body": "这是角色A" },')
mono('          { "id": 5, "type": "relation", "name": "本人", "target": 3, "label": "本人" },')
mono('          { "id": 6, "type": "media", "name": "开场", "media": "media/9f3c.mp4" }')
mono("        ] } ] } ] }")
mono("  ]")
mono("}", keep_next=False)

doc.add_heading("11  技术外壳与发布", level=1)

doc.add_heading("11.1  选型", level=2)
para("C# + WinForms + .NET 8，一个纯本地桌面程序。不联网、不内嵌浏览器、不依赖任何网页技术。")
para("要的就是 Windows 资源管理器本来的样子。图标网格、双击进入、返回上一层、就地改名、多选、框选、拖拽，全部用系统通用控件自带的行为，不做自绘皮肤、不做圆角卡片、不做现代设计语言。", bold_prefix="外观立场：")
para("Electron、Tauri 这类把浏览器内核塞进外壳的方案，以及需要订制才能像 Explorer 的 WPF、自带新风格界面的 WinUI 3。", bold_prefix="排除：")

doc.add_heading("11.2  落在哪个控件", level=2)
table(
    ["界面元素", "实现"],
    [
        ["桌面、文件夹内的视图", "ListView，LargeIcon 模式；同一时刻只显示一个"],
        ["文件夹图标", "SHGetFileInfo 取系统图标，与资源管理器一致"],
        ["就地改名 / 改 ID", "LabelEdit = true，F2 或慢双击触发"],
        ["多选、框选", "原生 SelectedItems，Ctrl 加选、Shift 连选"],
        ["拖拽换位、跨容器", "DoDragDrop + DragDrop 事件，落点即新顺序"],
        ["层级数据", "内存里的一棵树，切容器只换数据源"],
        ["存取", "System.Text.Json，先写临时文件再整体替换"],
    ],
    [130, 310],
)

doc.add_heading("11.3  打包发布", level=2)
para("交付形态是一个双击就能跑的 EXE：不安装运行时、不联网、不要管理员权限。", bold_prefix="目标：")
para("以下命令出自单文件、自包含的发布配置，产物直接可以发给别人：")
mono("dotnet publish -c Release -r win-x64 --self-contained true \\", keep_next=True)
mono("  -p:PublishSingleFile=true", keep_next=False)
para("WinForms 依赖运行期反射，裁剪后容易在弹对话框、读资源时崩，所以关闭 PublishTrimmed。", bold_prefix="不裁剪：")
para("程序图标、产品名 all wod、版本号、公司名写在 csproj 的属性里，发布出来的 EXE 带上这些信息，属性面板里看得见。")
para("把 .wod 关联到本程序，双击工作文件直接用 all wod 打开。关联只写当前用户（HKEY_CURRENT_USER），不需要管理员权限；首次保存时自动完成，设置页里有手动修复按钮，换位置运行会在下次保存时自动改到新路径。卸载时删掉这两处即可恢复。", bold_prefix="文件关联：")
para("安装程序仍未制作。单文件 EXE 本身就能单独运行，有没有安装器都能用。", bold_prefix="安装程序：")

doc.add_heading("12  关系目标搜索与读音", level=1)

doc.add_heading("12.1  搜索框", level=2)
para("搜索框放在「关系目标」下拉框下方，只在属性为「关系」时可用。")
para("所有候选项始终保留，搜索只改变显示顺序。名称、ID、数量都不变；匹配用实例名称，选中与保存关系目标仍用 ID。", bold_prefix="只改顺序：")
para("「未指定」永远排第一，不参与排序。", bold_prefix="固定首项：")
para("输入搜索词时保持已选目标的 ID，不自动跳到排序后的第一项。只有用户主动选择才改变关系目标。", bold_prefix="不自动选中：")
para("清空搜索框立刻恢复原始顺序。搜索词只是临时界面状态，不写入工作文件，也不产生未保存标记。", bold_prefix="清空复原：")

doc.add_heading("12.2  排序规则", level=2)
para("把整个搜索词当作一个连续片段，在候选名称里找首次出现的位置，位置从 0 起算，越小越靠前。")
para("候选项分三类，类别优先于位置：原文匹配（名称直接包含搜索词）→ 读音匹配（原文没有，但读音转写后能匹配）→ 没有匹配。")
para("同一类里按首次匹配位置升序；位置相同则保持候选项的原始顺序；没有匹配的全部保持原始顺序。原文匹配的位置按名称算，读音匹配的位置按转写后的读音字符串算。")
para("每个候选项带一个固定的原始序号，排序键是「匹配类别、首次匹配位置、原始序号」，三者依次升序。每次输入变化都从原始候选表重算，不沿用上一次结果，避免顺序漂移。", bold_prefix="排序键：")

doc.add_heading("12.3  读音层", level=2)
para("读音分三层，按顺序尝试，命中即用：")
bullet("汉字给不带声调的小写拼音，音节直接拼接：文件夹 → wenjianjia，温度 → wendu。", bold_prefix="一、中文拼音：")
bullet("其他文字逐字转写成小写 ASCII：Кирилл → kirill，かな → kana，한글 → hangeul，Café → cafe。泰文的前导元音按实际读音移到辅音之后。", bold_prefix="二、全脚本转写：")
bullet("假名按赫本式转写（含促音、长音、片假名）；汉字按日文读音处理，不套用中文拼音：山田 → yamada，東京 → toukyou，会社 → kaisha，陽菜 → hina。", bold_prefix="三、日文读音：")
para("没有读音结果的文字原样保留，仍照常参与原文匹配，候选项不丢。")

doc.add_heading("12.4  日文读音怎么定", level=2)
para("同一个汉字组合常有多套真实读音（山田有 やまだ、やまた、おおした 等多个候选），公开词典没有频率标注。解决顺序如下：")
para("姓氏以人口排序的 5000 条姓氏表为准，名字以名字数据集为准，JMdict 词条按词条自带的第一读音，都不在表里的才用逐字读音兜底。", bold_prefix="优先级：")
para("姓氏表 5000 条（含人口数）、名字 11346 条（含男女写法分组）、JMdict 汉字词 118708 条、enamdict 姓名池 379947 条、人工校正 18 条，合计 484962 条，压缩后约 3 MB。", bold_prefix="数据规模：")
para("先把「只有一个候选读音」的姓名条目当训练样本，统计每个字在首字位、非首字位的读音分布（含连浊），再用这个分布给多读音的名字打分定音。", bold_prefix="消歧方法：")

doc.add_heading("12.5  已知限制", level=2)
para("约 94% 的常见姓氏与全部常用名字能给出标准读法；生僻人名（当て字、熟字训）仍可能按字面读音拼，例如 旅人 取 たびと 而非 たびびと。这类只影响读音匹配，原文匹配不受影响。")
para("阿拉伯文与印度文字的元音符号只做到辅音骨架级。")

doc.add_heading("13  媒体与图标", level=1)

doc.add_heading("13.1  媒体导入", level=2)
para("把视频、音频、图片拖进当前打开的文件夹，就会生成一个属性为「媒体」的实例，文件字节原样写进 .wod 的 media/ 下。桌面只接收文件夹，所以导入必须先进入一个文件夹。")
para("媒体不转码、不压缩、不改名，保存时只写仍被实例引用的条目：删掉实例再保存，对应媒体一起消失。读取功能只输出文字，不导出媒体字节。", bold_prefix="存放规则：")

doc.add_heading("13.2  预览与播放", level=2)
para("双击媒体实例进入预览页，就像介绍、关系那样切到下一层，而不是交给外部程序。")
bullet("图片显示大图，可在「适应窗口」与「实际大小」之间切换。", bold_prefix="图片：")
bullet("内置播放器，带播放/暂停、进度、音量与时间；离开预览页立即停止播放。", bold_prefix="音频与视频：")
para("播放器使用系统自带的媒体栈，不内嵌浏览器。能否播放取决于系统解码器；常见的 MP4、MP3、WAV、WMV 可以直接放，冷门格式可能放不了。", bold_prefix="依赖：")

doc.add_heading("13.3  图标", level=2)
para("图标分两层，互不冲突：")
bullet("属性 / 正文页的「图标」只改这一个实例；选「跟随属性」清掉，回到默认。", bold_prefix="实例图标：")
bullet("设置页的「图标」按属性设默认值，对之后新建的实例生效，没单独设图的实例也跟着变。", bold_prefix="属性图标：")
para("图标以 PNG 内嵌在 document.json 里，随工作文件走，不依赖外部图片。媒体实例默认用系统缩略图当图标，所以视频能看到画面、图片能看到内容。", bold_prefix="存放：")

doc.add_heading("13.4  打包导出", level=2)
para("设置页的「打包工程…」把 document.json 与 media/ 原样摊到一个文件夹，用于备份、发给别人或交给版本管理。导出结果与 .wod 内容一致，只是不再压成单文件。")

doc.add_heading("13.5  边界", level=2)
para("媒体是原样存放的：拖进一个 200 MB 的视频，工作文件就大 200 MB，保存与复制也会跟着变慢。建议把成品素材压到合适大小再导入。")
para("播放窗口不提供剪辑、转码、截图功能；它只负责看和听。")

doc.add_heading("14  地图", level=1)

doc.add_heading("14.1  地图是什么", level=2)
para("属性为「地图」的容器实例，里面是一张 1450 × 1450 格的网格。左上角为 (1, 1)，显示坐标从 1 起算，内部存储从 0 起算。")
para("地图里能放两类东西：线段（格子上的笔画）和介绍（地图的子实例，每格一个）。同一格只能放其中一个。")

doc.add_heading("14.2  画线", level=2)
bullet("选择、线型（横线、竖线、右斜线、左斜线，以及八种半线）、放介绍、擦线、缩放。", bold_prefix="工具栏：")
bullet("按住左键拖动绘制，自动连线；擦线擦掉线段，介绍保留；按住 Shift 滚轮横向移动，Ctrl 滚轮缩放，Esc 回到选择。", bold_prefix="操作：")
bullet("选中线段或介绍后拖到空格即可移动，原位置保留。", bold_prefix="移动：")
bullet("「线色…」「亮度 %（0–200）」「发光」「背景…」作用于画笔；选中某条线段时作用于那一条。", bold_prefix="样式：")

doc.add_heading("14.3  右键与线段属性", level=2)
bullet("线段 → 「线段属性…」：名称、形状、颜色、亮度、发光、图标，或删除线段。", bold_prefix="右键网格：")
bullet("打开、属性 / 正文…（可设图标）、删除。", bold_prefix="右键介绍：")
bullet("在这里放介绍、地图背景…、地图属性 / 正文…。", bold_prefix="右键空格：")
para("线段可设图标，画的时候图标盖在线段上。线段可起名；没有名字也没有图标时，读取显示它的字形。画笔不继承图标和名字；用工具栏改线段颜色等属性时，它原有的图标和名字保留。")

doc.add_heading("14.4  读取地图", level=2)
para("读取地图时直接画成一张字符网格：列号在上、行号在左，左上角 (1, 1)。没有内容的行和列整条省略，行列号仍用真实坐标；被保留行列的交叉空格写「·」。")
bullet("线段显示字形（─ │ ╱ ╲ …），带图标的显示「图片」，起了名的显示名字。", bold_prefix="格子内容：")
bullet("名字三个字以内直接写在格子里，列宽跟着撑开；超过三个字格子写「?」，图下按坐标列出「(列, 行) 名字」，介绍附 ID。", bold_prefix="长名字：")
bullet("图下另列「格内介绍」，写出每个介绍的坐标、名称（ID）、正文与子实例。", bold_prefix="介绍明细：")
mono("王城地图（11）：地图 1450 × 1450 格，左上角为 (1, 1)，背景 #F0E8D8，共 7 项", keep_next=True)
mono("     1  2     3     5     6  7  9", keep_next=True)
mono("  1  │  │  ·     ·     ·     ·  ·", keep_next=True)
mono("  3  ·  ·  城门  ·     ·     ·  ·", keep_next=True)
mono("  5  ·  ·  ·     图片  北门  ·  ·", keep_next=True)
mono("  7  ·  ·  ·     ·     ·     ?  ·", keep_next=True)
mono("  9  ·  ·  ·     ·     ·     ·  ?", keep_next=True)
mono("", keep_next=True)
mono("  ? 对应：", keep_next=True)
mono("    (7, 7) 王城东门守卫（14）", keep_next=True)
mono("    (9, 9) 秘密通道入口", keep_next=True)
mono("", keep_next=True)
mono("  格内介绍：", keep_next=True)
mono("    (3, 3) 城门（12）：入口有守卫", keep_next=True)
mono("      守卫（13）", keep_next=True)
mono("    (7, 7) 王城东门守卫（14）", keep_next=False)

doc.add_heading("14.5  边界", level=2)
para("地图与其他实例一样可以复制、剪切、移动、删除；复制出来的地图，线段和介绍各自独立。网格上限 1450 × 1450 格，单格只能放一个对象。")

doc.add_heading("15  语言", level=1)

doc.add_heading("15.1  三种界面语言", level=2)
para("界面提供中文、English、日本語三种。入口在左侧栏最上面「语言」，菜单里固定用英文名 Chinese / English / Japanese。选中即切换，界面立刻重绘；选择记在 %APPDATA%\\all wod\\language.txt，下次启动沿用。")

doc.add_heading("15.2  换什么、不换什么", level=2)
bullet("菜单、按钮、状态栏、路径、对话框、设置页、使用说明、地图工具栏、媒体预览、类型名、错误提示。", bold_prefix="跟着换：")
bullet("读取输出始终中文（读取的是内容，不翻译）；已存在实例的名字与内容不动。", bold_prefix="不换：")

doc.add_heading("15.3  新建与示例", level=2)
para("切换语言之后新建的实例，默认名与类型显示名跟当前语言（新建文件夹 → New folder / 新しいフォルダー，角色 → Character / キャラクター）；已有实例的名字不会改。")
para("示例含三个世界：初始世界（中文）、Initial World（英文）、はじまりの世界（日文），各带一套角色、地点、历史与关系。")

doc.add_heading("15.4  数据不变", level=2)
para("工作文件格式不变，语言偏好不写进 .wod；界面语言只影响显示和此后新建实例的默认名。")

doc.add_heading("附录 A  怎么说这个东西", level=1)

doc.add_heading("A.1  一句话", level=2)
para("all wod 是一个把角色和世界一层层装起来、点进去就能编、编完能整段导出的软件。")

doc.add_heading("A.2  三十秒版", level=2)
para("打开就是一张桌面，桌面上放文件夹。文件夹里能放文件夹，也能放世界。点进世界，里面是角色、物品、规则、技能、地点、历史。角色底下还能继续挂介绍和关系。所有东西都是实例，靠 ID 认，改名字不断链，删了才显示「该对象已消失」。摆的顺序想调就拖，想搬就复制剪切粘贴。给关系选目标时，下拉框下面能搜：中文、日文读音、英文拼法都能把候选提到前面。要拿走内容，点读取，出一段字符串，另存成什么格式都行。工作存成一个 .wod 文件，双击就能打开。")

doc.add_heading("A.3  对开发者", level=2)
para("一棵有序树，节点统一，靠类型区分。每个节点一个 ID，引用存 ID；改 ID 全链跟着改，真删才失效，占位不塌缩。容器持有子节点的顺序，拖拽改顺序，不碰内容。复制带整棵子树、全部换新 ID；剪切只换父节点、ID 不动。编辑全程只在内存，点保存才整份提交到磁盘，没有自动保存，也没有撤销。导出是深度优先按序拼接的一整段字符串，除 ID 外不带格式；另存即落盘，不落就随进程销毁。")

doc.add_heading("A.4  对用户", level=2)
para("跟电脑上建文件夹一样，一层套一层。不一样的是文件夹里能建「世界」，世界里能建角色、地点这些东西，角色身上还能挂介绍和关系。名字随便改，改名不会把别处指向它的地方弄坏；删了才会在别处显示「已经没了」。顺序拖一下就换。给关系挑目标的时候，下面的搜索框用中文、日文读音或者英文拼法都能筛。改完记得点保存，不点保存关了软件，这一回白干。下次打开软件会自己接着上次那份继续。做完点读取，整段内容就出来了，想存成什么就存成什么。")

out = "all wod 软件定义.docx"
doc.save(out)
print("saved:", out)
