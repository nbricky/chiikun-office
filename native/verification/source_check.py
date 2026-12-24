from pathlib import Path
import re,xml.etree.ElementTree as ET
root=Path(__file__).parent.parent
for p in root.rglob('*.csproj'):
 ET.parse(p)
 print('PASS XML project',p.relative_to(root))
for p in root.rglob('*.cs'):
 if 'baseline_reference_only' in p.parts:continue
 raw=p.read_text()
 assert not any(x in raw for x in ('WebView2','Process.Start(','HttpClient','WebBrowser','window.chrome','httpClient')),p
 rx=r'(?s)/\*.*?\*/|//[^\n]*|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\''
 s=re.sub(rx,lambda m:'\n'*m.group().count('\n')+' '*(len(m.group())-m.group().count('\n')),raw)
 stk=[]
 for i,c in enumerate(s):
  if c in '([{':stk.append(c)
  if c in ')]}':
   assert stk and '([{'.index(stk[-1])==')]}'.index(c),(p,s.count('\n',0,i)+1,c)
   stk.pop()
 assert not stk,p
 print('PASS balanced delimiters (not compile)',p.relative_to(root))
print('PASS native C# source browser/HTTP API text scan (not an OS network audit)')
