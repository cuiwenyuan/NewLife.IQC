# -*- coding: utf-8 -*-
"""渲染 Doc/17 分类模板解析链大图 PNG（PyMuPDF 矢量绘制，3x 高清输出）。
运行：python tools/render_doc25_chain.py
输出：Doc/17-分类模板解析链.png
"""
import fitz

W, H = 1800, 1080  # 页面 pt；matrix 3x → 5400x3240 px
MSYH = "C:/Windows/Fonts/msyh.ttc"
MSYHBD = "C:/Windows/Fonts/msyhbd.ttc"

# 配色
INK = (0.13, 0.16, 0.22)      # 主文字
GRAY = (0.45, 0.50, 0.56)     # 次文字
BLUE = (0.145, 0.39, 0.71)    # 外观
GREEN = (0.02, 0.59, 0.41)    # 功能
ORANGE = (0.85, 0.47, 0.02)   # 测量
RED = (0.72, 0.11, 0.11)      # 中断
BG_CARD = (1, 1, 1)
BG_TITLE = (0.96, 0.97, 0.99)

LANE_BG = {
    "visual": (0.93, 0.95, 0.99),
    "function": (0.92, 0.97, 0.94),
    "dimension": (0.99, 0.96, 0.90),
}

doc = fitz.open()
page = doc.new_page(width=W, height=H)
page.insert_font(fontname="yh", fontfile=MSYH)
page.insert_font(fontname="yhbd", fontfile=MSYHBD)
FONT_YH = fitz.Font(fontfile=MSYH)
FONT_YHBD = fitz.Font(fontfile=MSYHBD)

def text(x, y, s, size=11, color=INK, bold=False, align="l"):
    """insert_text 的 y 是基线；简单左对齐或居中（按估宽）。"""
    f = "yhbd" if bold else "yh"
    fobj = FONT_YHBD if bold else FONT_YH
    if align != "l":
        w = fobj.text_length(s, fontsize=size)
        x = x - w / 2 if align == "c" else x - w
    page.insert_text((x, y), s, fontsize=size, fontname=f, color=color)

def textbox(rect, s, size=11, color=INK, bold=False):
    page.insert_textbox(rect, s, fontsize=size, fontname="yhbd" if bold else "yh", color=color, align=0)

def card(rect, border, width=1.6, fill=BG_CARD, radius=6):
    page.draw_rect(rect, color=border, fill=fill, width=width, radius=radius / max(rect.width, rect.height) * 2 * 0.5)

def arrow(p1, p2, color, width=2.0, dash=None, head=7):
    page.draw_line(p1, p2, color=color, width=width, dashes=dash)
    import math
    ang = math.atan2(p2[1] - p1[1], p2[0] - p1[0])
    a1 = (p2[0] - head * math.cos(ang - 0.42), p2[1] - head * math.sin(ang - 0.42))
    a2 = (p2[0] - head * math.cos(ang + 0.42), p2[1] - head * math.sin(ang + 0.42))
    page.draw_polyline([a1, p2, a2], color=color, width=width, fill=color, closePath=True)

# ============ 标题 ============
page.draw_rect(fitz.Rect(0, 0, W, 100), fill=BG_TITLE, color=None)
text(W / 2, 52, "IQC 分类模板解析链", 26, INK, bold=True, align="c")
text(W / 2, 84, "解析规则：料号例外 > 族默认 > 空（0 = 该类不检）  ·  外观 / 功能 / 测量三类模板独立解析  ·  建单即快照，模板后改不影响历史单", 13, GRAY, align="c")

# ============ 泳道背景 ============
lanes = {"visual": (150, 330), "function": (350, 530), "dimension": (550, 730)}
lane_names = {"visual": ("外观 Visual", BLUE), "function": ("功能 Function", GREEN), "dimension": ("测量 Dimension", ORANGE)}
for k, (y0, y1) in lanes.items():
    page.draw_rect(fitz.Rect(20, y0, W - 20, y1), fill=LANE_BG[k], color=None)
    name, c = lane_names[k]
    text(32, y0 + 22, name, 12, c, bold=True)

# ============ C1 料号 ============
c1 = fitz.Rect(30, 160, 370, 740)
card(c1, INK, 2.2, fill=(1, 1, 1))
text(200, 188, "ItemMaster 料号", 15, INK, bold=True, align="c")

slots = [
    ("DefaultVisualPlanId", "外观例外指针", 225, BLUE),
    ("DefaultFunctionPlanId", "功能例外指针", 425, GREEN),
    ("DefaultDimensionPlanId", "测量例外指针", 625, ORANGE),
]
slot_right = []
for code, cn, y, c in slots:
    r = fitz.Rect(48, y, 352, y + 62)
    card(r, c, 1.8)
    text(200, y + 26, code, 12.5, INK, bold=True, align="c")
    text(200, y + 48, cn, 10.5, GRAY, align="c")
    slot_right.append((y + 31, c))

# 例外直锁：一条干线表达三槽位共性
arrow((370, 205), (410, 205), INK, 2.2)
page.draw_line((410, 205), (410, 128), color=INK, width=2.2)
arrow((410, 128), (920, 128), INK, 2.2)
page.draw_line((920, 128), (920, 168), color=INK, width=2.2)
page.insert_text((470, 120), "指针 ≠ 0：料号例外直接锁定该方案版本行（优先级最高）", fontsize=11.5, fontname="yhbd", color=INK)

# ============ C2 族默认 ============
pf = fitz.Rect(450, 190, 780, 470)
card(pf, BLUE, 1.8)
text(615, 220, "ProductFamily 产品族", 14, BLUE, bold=True, align="c")
textbox(fitz.Rect(465, 240, 765, 460), "DefaultVisualPlanId  外观族默认\nDefaultFunctionPlanId  功能族默认\n\n未归属族（=0）时该类取「空」→ 不检", 11, INK)

sf = fitz.Rect(450, 560, 780, 720)
card(sf, ORANGE, 1.8)
text(615, 590, "SpecFamily 规格族", 14, ORANGE, bold=True, align="c")
textbox(fitz.Rect(465, 608, 765, 712), "DefaultDimensionPlanId  测量族默认\n（ProductFamilyId 仅归类，不参与解析）", 11, INK)

# 槽位 → 族默认 虚线回退
for (yc, c), (code, cn, y, _) in zip(slot_right, slots):
    src = (370, y + 31)
    dst = (450, y + 31)
    arrow(src, dst, c, 1.8, dash="[4 4] 0")
text(410, 242, "0=回退", 10, GRAY, align="c")
text(410, 457, "0=回退", 10, GRAY, align="c")
text(410, 650, "0=回退", 10, GRAY, align="c")

# 族默认 → 模板库
arrow((780, 300), (855, 300), BLUE, 2.0)
text(818, 292, "族默认", 9.5, BLUE, align="c")
arrow((780, 640), (855, 640), ORANGE, 2.0)
text(818, 632, "族默认", 9.5, ORANGE, align="c")

# ============ C3 模板库 ============
ip = fitz.Rect(855, 165, 1130, 740)
card(ip, INK, 2.4, fill=(0.985, 0.985, 1.0))
text(992, 196, "InspectPlan", 15, INK, bold=True, align="c")
text(992, 216, "检验方案模板库", 12, INK, align="c")
textbox(fitz.Rect(870, 232, 1115, 560), "PlanCode + Version\n（同码多版本，指针锁版本行）\n\nCategory：\n  Visual / Function / Dimension\n\n状态机：\n  Draft → Published（冻结只读）\n  改发布版 = 新版本行 + 重新绑定", 11, INK)
page.draw_rect(fitz.Rect(870, 600, 1115, 640), color=GRAY, width=1.0, fill=None)
text(992, 625, "历史单据引用旧版本不受影响", 9.5, GRAY, align="c")

# ============ C4 明细 + 规格 ============
ipi = fitz.Rect(1225, 360, 1520, 520)
card(ipi, GREEN, 1.8)
text(1372, 390, "InspectPlanItem", 13.5, GREEN, bold=True, align="c")
textbox(fitz.Rect(1240, 405, 1505, 512), "方案明细行（PlanId 锁版本）\nInspectItemCode → 检验项字典\n公差 / 抽检规则 / 检具随版本冻结", 10.5, INK)

spec = fitz.Rect(1225, 575, 1520, 745)
card(spec, ORANGE, 1.8)
text(1372, 603, "ItemDimensionSpec", 13.5, ORANGE, bold=True, align="c")
textbox(fitz.Rect(1240, 616, 1505, 720), "料号尺寸规格长表\n(ItemCode, InspectItemCode) 唯一\n逐项覆盖：标准值 / 公差 / 检具 /\n单位 / 小数位", 10.5, INK)
text(1372, 762, "缺规格或停用 → 中断建单（防漏检）", 10.5, RED, bold=True, align="c")

# 模板库 → 明细 / 规格
arrow((1130, 440), (1225, 440), GREEN, 2.0)
text(1177, 432, "按类取明细", 9, GRAY, align="c")
arrow((1130, 650), (1225, 660), ORANGE, 2.0)
text(1177, 642, "测量基线", 9, GRAY, align="c")

# ============ C5 解析引擎 → 检验单 ============
prs = fitz.Rect(1600, 390, 1775, 520)
card(prs, RED, 2.0, fill=(1.0, 0.965, 0.965))
text(1687, 418, "PlanResolveService", 12.5, RED, bold=True, align="c")
textbox(fitz.Rect(1612, 432, 1765, 512), "解析：料号例外 >\n族默认 > 空", 10.5, INK)

io = fitz.Rect(1600, 560, 1775, 760)
card(io, INK, 2.2, fill=(0.96, 0.99, 0.96))
text(1687, 588, "InspectionOrder", 13, INK, bold=True, align="c")
textbox(fitz.Rect(1612, 600, 1765, 752), "检验单建单快照：\n三模板 Id + 标准值/\n上下限 + ItemCode/\nSupplierCode", 10.5, INK)

arrow((1520, 440), (1600, 445), GREEN, 2.0)
arrow((1520, 660), (1600, 470), ORANGE, 2.0)
text(1562, 430, "汇总", 9, GRAY, align="c")
arrow((1687, 520), (1687, 560), INK, 2.0)
text(1750, 545, "快照", 9, GRAY, align="c")

# ============ 图例 ============
lg = fitz.Rect(30, 800, 1775, 1045)
page.draw_rect(lg, color=(0.8, 0.83, 0.87), width=1.2, fill=(0.985, 0.99, 1.0))
text(52, 832, "图例与关键约定", 13, INK, bold=True)

page.draw_line((52, 862), (110, 862), color=INK, width=2.2)
text(120, 866, "实线 = Id 指针（锁定具体方案版本行）", 11, INK)
page.draw_line((52, 892), (110, 892), color=GRAY, width=1.8, dashes="[4 4] 0")
text(120, 896, "虚线 = 指针为 0 时回退族默认（0 = 该类不检，不是配置错误）", 11, INK)

text(52, 930, "三类模板独立成指针槽位：产品族提供外观/功能默认，规格族提供测量默认；料号可逐类例外覆盖。", 11, INK)
text(52, 958, "换版纪律：Published 版本冻结只读；改模板 = 新版本行 + 方案绑定页重新指指针。", 11, INK)
text(52, 986, "快照三处：检验单三模板 Id、检验单项标准值/上下限、收货单行 PlanId——基础数据后改不回溯单据。", 11, INK)
text(52, 1014, "主数据/字典物理禁删（业务码被单据引用），仅逻辑删除；解析与下拉排除 Deleted 行。", 11, INK)

pix = page.get_pixmap(matrix=fitz.Matrix(3, 3), alpha=False)
out = "Doc/17-分类模板解析链.png"
pix.save(out)
print("saved", out, pix.width, "x", pix.height)
