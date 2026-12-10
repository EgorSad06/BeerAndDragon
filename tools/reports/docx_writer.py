#!/usr/bin/env python3
"""Минимальный генератор отчётов .docx без сторонних пакетов (только zipfile): титульный лист ГУАП, заголовки, абзацы,
нумерованные пункты, таблицы с подписью «Таблица N — …», рисунки PNG с подписью «Рисунок N — …», фрагменты кода,
номера страниц в нижнем колонтитуле (на титульном листе номер не показывается).

Оформление как у отчётов прошлых практик: A4, поля 30/15/20/20 мм, Times New Roman 14 пт, межстрочный 1,5, отступ
первой строки 1,25 см, выравнивание по ширине; в таблицах — 12 пт, одинарный интервал, строка заголовка повторяется.
Разметка в тексте: `код` — моноширинный шрифт, **жирный**.
"""
import re
import struct
import zipfile
from xml.sax.saxutils import escape

W_NS = ('xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" '
        'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" '
        'xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" '
        'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" '
        'xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"')
FONT = '<w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman" w:cs="Times New Roman" w:eastAsia="Times New Roman"/>'
MONO = '<w:rFonts w:ascii="Courier New" w:hAnsi="Courier New" w:cs="Courier New" w:eastAsia="Courier New"/>'
TEXT_WIDTH_TWIPS = 9355          # 210 мм − 30 − 15 мм


def _t(text):
    return f'<w:t xml:space="preserve">{escape(text)}</w:t>'


def runs(text, size=28, bold=False, italic=False):
    """Разбивает текст по разметке `код` и **жирный** на фрагменты w:r."""
    out = []
    for part in re.split(r"(`[^`]+`|\*\*[^*]+\*\*)", text):
        if not part:
            continue
        b, mono, s = bold, False, part
        if part.startswith("`") and part.endswith("`"):
            mono, s = True, part[1:-1]
        elif part.startswith("**") and part.endswith("**"):
            b, s = True, part[2:-2]
        sz = size - 4 if mono and size >= 24 else size
        rpr = (MONO if mono else FONT) + ("<w:b/><w:bCs/>" if b else "") + ("<w:i/>" if italic else "") + \
            f'<w:sz w:val="{sz}"/><w:szCs w:val="{sz}"/>'
        out.append(f"<w:r><w:rPr>{rpr}</w:rPr>{_t(s)}</w:r>")
    return "".join(out)


def png_size(path):
    with open(path, "rb") as fh:
        head = fh.read(24)
    w, h = struct.unpack(">II", head[16:24])
    return w, h


class Report:
    def __init__(self):
        self.body = []
        self.media = []           # (имя в архиве, путь)
        self.table_no = 0
        self.figure_no = 0
        self.title_done = False

    # ---------- титульный лист ----------
    def title_page(self, number, title, discipline, year="2026", city="Санкт-Петербург"):
        def centered(text, before=0, bold=False):
            return (f'<w:p><w:pPr><w:spacing w:before="{before}" w:after="0" w:line="360" w:lineRule="auto"/><w:jc w:val="center"/></w:pPr>'
                    f'{runs(text, bold=bold)}</w:p>')

        def left(text, before=0):
            return f'<w:p><w:pPr><w:spacing w:before="{before}" w:after="0" w:line="360" w:lineRule="auto"/></w:pPr>{runs(text)}</w:p>'

        b = self.body
        b.append(centered("ГУАП", bold=True))
        b.append(centered("КАФЕДРА № <номер кафедры>", before=120))
        b.append(left("ОТЧЁТ ЗАЩИЩЁН С ОЦЕНКОЙ", before=600))
        b.append(left("ПРЕПОДАВАТЕЛЬ"))
        cells = [("<должность, уч. степень, звание>", 3600, True), ("", 300, False), ("", 2400, True), ("", 300, False), ("<инициалы, фамилия>", 2755, True)]
        sub = ["должность, уч. степень, звание", "", "подпись, дата", "", "инициалы, фамилия"]
        rows = []
        for texts, size in (([c[0] for c in cells], 24), (sub, 20)):
            tcs = []
            for (txt, (_, wdt, line)) in zip(texts, cells):
                bottom = '<w:bottom w:val="single" w:sz="4" w:color="000000"/>' if (line and size == 24) else '<w:bottom w:val="nil"/>'
                tcs.append(f'<w:tc><w:tcPr><w:tcW w:w="{wdt}" w:type="dxa"/><w:tcBorders><w:top w:val="nil"/><w:left w:val="nil"/>{bottom}<w:right w:val="nil"/></w:tcBorders></w:tcPr>'
                           f'<w:p><w:pPr><w:jc w:val="center"/></w:pPr>{runs(txt, size=size)}</w:p></w:tc>')
            rows.append("<w:tr>" + "".join(tcs) + "</w:tr>")
        b.append('<w:tbl><w:tblPr><w:tblW w:w="9355" w:type="dxa"/><w:tblLayout w:type="fixed"/></w:tblPr><w:tblGrid>' +
                 "".join(f'<w:gridCol w:w="{c[1]}"/>' for c in cells) + "</w:tblGrid>" + "".join(rows) + "</w:tbl>")
        b.append(centered(f"ОТЧЁТ О ПРАКТИЧЕСКОЙ РАБОТЕ № {number}", before=1200, bold=True))
        b.append(centered(title, before=240))
        b.append(centered(f"по {discipline}", before=240))
        b.append(f'<w:p><w:pPr><w:spacing w:before="1600" w:after="0" w:line="360" w:lineRule="auto"/></w:pPr>{runs("РАБОТУ ВЫПОЛНИЛ")}</w:p>')
        b.append('<w:p><w:pPr><w:spacing w:before="0" w:after="0" w:line="360" w:lineRule="auto"/><w:tabs><w:tab w:val="left" w:pos="4500"/></w:tabs></w:pPr>'
                 f'{runs("СТУДЕНТ ГР. № <группа>")}<w:r><w:tab/></w:r>{runs("______________   <Фамилия И.О.>")}</w:p>')
        b.append(centered(f"{city} {year}", before=2400))
        b.append('<w:p><w:r><w:br w:type="page"/></w:r></w:p>')
        self.title_done = True

    # ---------- текст ----------
    def h1(self, text):
        self.body.append(f'<w:p><w:pPr><w:pStyle w:val="Heading1"/><w:keepNext/><w:spacing w:before="240" w:after="120" w:line="360" w:lineRule="auto"/>'
                         f'<w:ind w:firstLine="709"/></w:pPr>{runs(text, bold=True)}</w:p>')

    def h2(self, text):
        self.body.append(f'<w:p><w:pPr><w:pStyle w:val="Heading2"/><w:keepNext/><w:spacing w:before="180" w:after="60" w:line="360" w:lineRule="auto"/>'
                         f'<w:ind w:firstLine="709"/></w:pPr>{runs(text, bold=True)}</w:p>')

    def p(self, text, indent=True, align="both", keep_next=False):
        ind = '<w:ind w:firstLine="709"/>' if indent else ""
        kn = "<w:keepNext/>" if keep_next else ""
        self.body.append(f'<w:p><w:pPr>{kn}<w:spacing w:before="0" w:after="0" w:line="360" w:lineRule="auto"/>{ind}<w:jc w:val="{align}"/></w:pPr>{runs(text)}</w:p>')

    def items(self, texts, start=1, marker="{n})"):
        for i, t in enumerate(texts):
            self.p(marker.format(n=start + i) + " " + t)

    def code(self, text, size=18):
        lines = text.rstrip("\n").split("\n")
        for i, line in enumerate(lines):
            after = 120 if i == len(lines) - 1 else 0
            self.body.append(f'<w:p><w:pPr><w:keepLines/>{"<w:keepNext/>" if i < len(lines) - 1 else ""}<w:spacing w:before="0" w:after="{after}" w:line="240" w:lineRule="auto"/>'
                             f'<w:ind w:left="567"/></w:pPr><w:r><w:rPr>{MONO}<w:sz w:val="{size}"/><w:szCs w:val="{size}"/></w:rPr>{_t(line)}</w:r></w:p>')

    # ---------- таблица ----------
    def table(self, caption, header, rows, widths=None, size=22):
        self.table_no += 1
        n = len(header)
        widths = widths or [1] * n
        total = sum(widths)
        tw = [int(TEXT_WIDTH_TWIPS * w / total) for w in widths]
        self.body.append(f'<w:p><w:pPr><w:keepNext/><w:spacing w:before="120" w:after="0" w:line="360" w:lineRule="auto"/><w:jc w:val="left"/></w:pPr>'
                         f'{runs(f"Таблица {self.table_no} — {caption}")}</w:p>')
        border = '<w:tblBorders>' + "".join(f'<w:{s} w:val="single" w:sz="4" w:space="0" w:color="000000"/>' for s in ("top", "left", "bottom", "right", "insideH", "insideV")) + '</w:tblBorders>'
        xml = [f'<w:tbl><w:tblPr><w:tblW w:w="{TEXT_WIDTH_TWIPS}" w:type="dxa"/>{border}<w:tblLayout w:type="fixed"/>'
               '<w:tblCellMar><w:top w:w="28" w:type="dxa"/><w:left w:w="80" w:type="dxa"/><w:bottom w:w="28" w:type="dxa"/><w:right w:w="80" w:type="dxa"/></w:tblCellMar></w:tblPr>'
               '<w:tblGrid>' + "".join(f'<w:gridCol w:w="{w}"/>' for w in tw) + '</w:tblGrid>']

        def row(cells, head):
            trpr = '<w:trPr><w:tblHeader/><w:cantSplit/></w:trPr>' if head else '<w:trPr><w:cantSplit/></w:trPr>'
            tcs = []
            jc = '<w:jc w:val="center"/>' if head else ""
            for c, w in zip(cells, tw):
                paras = str(c).split("\n")
                body = "".join(f'<w:p><w:pPr><w:spacing w:before="0" w:after="0" w:line="240" w:lineRule="auto"/>'
                               f'{jc}</w:pPr>{runs(t, size=size, bold=head)}</w:p>' for t in paras)
                tcs.append(f'<w:tc><w:tcPr><w:tcW w:w="{w}" w:type="dxa"/></w:tcPr>{body}</w:tc>')
            return f"<w:tr>{trpr}" + "".join(tcs) + "</w:tr>"

        xml.append(row(header, True))
        for r in rows:
            if len(r) != n:
                raise ValueError(f"таблица «{caption}»: в строке {len(r)} ячеек вместо {n}: {r}")
            xml.append(row(r, False))
        xml.append("</w:tbl>")
        self.body.append("".join(xml))
        self.body.append('<w:p><w:pPr><w:spacing w:before="0" w:after="120"/></w:pPr></w:p>')
        return self.table_no

    # ---------- рисунок ----------
    def figure(self, path, caption, width_cm=16.5):
        self.figure_no += 1
        name = f"image{self.figure_no}.png"
        self.media.append((name, path))
        w, h = png_size(path)
        max_w = width_cm * 360000
        cx = int(min(max_w, w * 9525))              # 96 dpi: 1 пиксель = 9525 EMU
        cy = int(cx * h / w)
        max_h = 22 * 360000
        if cy > max_h:
            cy = int(max_h)
            cx = int(cy * w / h)
        rid = f"rIdImg{self.figure_no}"
        self.body.append(
            f'<w:p><w:pPr><w:keepNext/><w:spacing w:before="120" w:after="0"/><w:jc w:val="center"/></w:pPr><w:r><w:drawing>'
            f'<wp:inline distT="0" distB="0" distL="0" distR="0"><wp:extent cx="{cx}" cy="{cy}"/><wp:docPr id="{self.figure_no}" name="{name}"/>'
            f'<a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:pic>'
            f'<pic:nvPicPr><pic:cNvPr id="{self.figure_no}" name="{name}"/><pic:cNvPicPr/></pic:nvPicPr>'
            f'<pic:blipFill><a:blip r:embed="{rid}"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>'
            f'<pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></pic:spPr>'
            f'</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>')
        self.body.append(f'<w:p><w:pPr><w:spacing w:before="60" w:after="160" w:line="360" w:lineRule="auto"/><w:jc w:val="center"/></w:pPr>'
                         f'{runs(f"Рисунок {self.figure_no} — {caption}")}</w:p>')
        return self.figure_no

    # ---------- сохранение ----------
    def save(self, path, title="Отчёт"):
        sect = ('<w:sectPr><w:footerReference w:type="default" r:id="rIdFooter"/><w:footerReference w:type="first" r:id="rIdFooterFirst"/>'
                '<w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1134" w:right="850" w:bottom="1134" w:left="1701" w:header="708" w:footer="708" w:gutter="0"/>'
                '<w:titlePg/></w:sectPr>')
        doc = f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document {W_NS}><w:body>{"".join(self.body)}{sect}</w:body></w:document>'
        rels = ['<Relationship Id="rIdStyles" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>',
                '<Relationship Id="rIdSettings" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings" Target="settings.xml"/>',
                '<Relationship Id="rIdFooter" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer" Target="footer1.xml"/>',
                '<Relationship Id="rIdFooterFirst" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer" Target="footer2.xml"/>']
        for i, (name, _) in enumerate(self.media, 1):
            rels.append(f'<Relationship Id="rIdImg{i}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/{name}"/>')
        styles = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
                  f'<w:docDefaults><w:rPrDefault><w:rPr>{FONT}<w:sz w:val="28"/><w:szCs w:val="28"/><w:lang w:val="ru-RU"/></w:rPr></w:rPrDefault><w:pPrDefault/></w:docDefaults>'
                  '<w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>'
                  '<w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/>'
                  f'<w:pPr><w:outlineLvl w:val="0"/></w:pPr><w:rPr>{FONT}<w:b/><w:bCs/><w:sz w:val="28"/><w:szCs w:val="28"/></w:rPr></w:style>'
                  '<w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:qFormat/>'
                  f'<w:pPr><w:outlineLvl w:val="1"/></w:pPr><w:rPr>{FONT}<w:b/><w:bCs/><w:sz w:val="28"/><w:szCs w:val="28"/></w:rPr></w:style>'
                  '<w:style w:type="table" w:default="1" w:styleId="TableNormal"><w:name w:val="Normal Table"/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/>'
                  '<w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>'
                  '</w:styles>')
        footer = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:ftr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
                  f'<w:p><w:pPr><w:jc w:val="center"/></w:pPr><w:r><w:rPr>{FONT}<w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="begin"/></w:r>'
                  f'<w:r><w:rPr>{FONT}<w:sz w:val="24"/></w:rPr><w:instrText xml:space="preserve"> PAGE </w:instrText></w:r>'
                  f'<w:r><w:rPr>{FONT}<w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="separate"/></w:r><w:r><w:rPr>{FONT}<w:sz w:val="24"/></w:rPr><w:t>2</w:t></w:r>'
                  f'<w:r><w:rPr>{FONT}<w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="end"/></w:r></w:p></w:ftr>')
        footer_first = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:ftr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:p/></w:ftr>')
        settings = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
                    '<w:defaultTabStop w:val="709"/><w:characterSpacingControl w:val="doNotCompress"/><w:compat><w:compatSetting w:name="compatibilityMode" '
                    'w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat></w:settings>')
        ctypes = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                  '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/>'
                  '<Default Extension="png" ContentType="image/png"/>'
                  '<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>'
                  '<Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/>'
                  '<Override PartName="/word/settings.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml"/>'
                  '<Override PartName="/word/footer1.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml"/>'
                  '<Override PartName="/word/footer2.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml"/>'
                  '<Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>'
                  '<Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml"/></Types>')
        root_rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                     '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>'
                     '<Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/>'
                     '<Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml"/></Relationships>')
        core = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" '
                'xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">'
                f'<dc:title>{escape(title)}</dc:title><dc:creator>BeerAndDragon</dc:creator><dc:language>ru-RU</dc:language></cp:coreProperties>')
        app = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties">'
               '<Application>tools/reports/docx_writer.py</Application></Properties>')
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
            z.writestr("[Content_Types].xml", ctypes)
            z.writestr("_rels/.rels", root_rels)
            z.writestr("docProps/core.xml", core)
            z.writestr("docProps/app.xml", app)
            z.writestr("word/document.xml", doc)
            z.writestr("word/styles.xml", styles)
            z.writestr("word/settings.xml", settings)
            z.writestr("word/footer1.xml", footer)
            z.writestr("word/footer2.xml", footer_first)
            z.writestr("word/_rels/document.xml.rels",
                       '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                       + "".join(rels) + "</Relationships>")
            for name, src in self.media:
                z.write(src, "word/media/" + name)
