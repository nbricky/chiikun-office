from pathlib import Path
from zipfile import ZipFile
from lxml import etree
from docx import Document
from openpyxl import load_workbook
p=Path(__file__).resolve().parent
d=Document(p/'test-output.docx')
assert [q.text for q in d.paragraphs if q.text]==['测试报告','中文正文 加粗','第二页']
assert len(d.inline_shapes)==1 and len(d.tables)==1
assert d.tables[0].cell(0,0).text==d.tables[0].cell(0,1).text=='合并测试'
assert d.sections[0].header.paragraphs[0].text=='CHiiKUN'
assert 'Internal' in d.sections[0].footer.paragraphs[0].text
assert d.paragraphs[1].paragraph_format.line_spacing==1.5
assert '123456' in d.tables[0].cell(0,0)._tc.xml
w=load_workbook(p/'test-output.xlsx');assert w.active['D6'].value=='=SUM(D2:D5)' and len(w.active._charts)==1
assert w.active['A1'].border.top.style=='medium' and w.active['A1'].border.top.color.rgb=='FF123456'
assert w.active['B2'].border.right.style=='dashed'
assert w.active._charts[0].ser[0].val.numRef.f=="'费用明细'!$D$2:$D$5"
assert load_workbook(p/'test-output.xlsx',data_only=True).active['D6'].value==627
for f in p.glob('test-output.*'):
 with ZipFile(f) as z:
  assert not z.testzip()
  for n in z.namelist():
   if n.endswith(('.xml','.rels')): etree.fromstring(z.read(n))
 print(f.name, 'ZIP CRC + XML independent parse PASS')
print('python-docx: document, embedded picture, gridSpan, header/footer PASS')
print('openpyxl: formulas, cached values, native editable chart PASS')
d=Document(p/'direct-saved.docx')
assert d.paragraphs[0].text=='直接保存测试'
assert any('第一项' in q.text and q._p.xpath('./w:pPr/w:numPr') for q in d.paragraphs)
assert any(q.paragraph_format.first_line_indent and q.paragraph_format.first_line_indent.twips==240 for q in d.paragraphs)
assert any(r.font.superscript for q in d.paragraphs for r in q.runs)
w=load_workbook(p/'direct-saved.xlsx');assert w.active['C2'].value==42
r=load_workbook(p/'rules.xlsx');assert r.active.freeze_panes=='B2' and len(r.active.data_validations.dataValidation)==1 and len(r.active.conditional_formatting)==1
from openpyxl.styles.numbers import is_date_format; assert is_date_format(r.active['E1'].number_format)
print('Direct saved DOCX + XLSX and rule workbook independent read PASS')
