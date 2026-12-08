from zipfile import ZipFile
from xml.etree import ElementTree as ET
p='output/presentations/Presentacion_PCG_Unidad_III.pptx'; ns={'p':'http://schemas.openxmlformats.org/presentationml/2006/main','r':'http://schemas.openxmlformats.org/officeDocument/2006/relationships','a':'http://schemas.openxmlformats.org/drawingml/2006/main'}
with ZipFile(p) as z:
 root=ET.fromstring(z.read('ppt/presentation.xml')); rels=ET.fromstring(z.read('ppt/_rels/presentation.xml.rels')); mp={r.attrib['Id']:r.attrib['Target'] for r in rels}
 for el in root.find('p:sldIdLst',ns):
  target=mp[el.attrib['{'+ns['r']+'}id']].lstrip('/'); s=ET.fromstring(z.read(target)); texts=[x.text for x in s.findall('.//a:t',ns) if x.text]; print(target, texts[:3])

