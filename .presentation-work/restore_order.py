from zipfile import ZipFile, ZIP_DEFLATED
from xml.etree import ElementTree as ET
from pathlib import Path
import tempfile, os
ppt=Path(r'output/presentations/Presentacion_PCG_Unidad_III.pptx')
ns={'p':'http://schemas.openxmlformats.org/presentationml/2006/main','r':'http://schemas.openxmlformats.org/officeDocument/2006/relationships'}
fd,tmp=tempfile.mkstemp(suffix='.pptx',dir=ppt.parent); os.close(fd)
with ZipFile(ppt,'r') as src, ZipFile(tmp,'w',ZIP_DEFLATED) as dst:
 rels=ET.fromstring(src.read('ppt/_rels/presentation.xml.rels'))
 rid_to_num={r.attrib['Id']:int(r.attrib['Target'].rsplit('slide',1)[1].split('.')[0]) for r in rels if 'slides/slide' in r.attrib['Target']}
 for item in src.infolist():
  data=src.read(item.filename)
  if item.filename=='ppt/presentation.xml':
   root=ET.fromstring(data); lst=root.find('p:sldIdLst',ns); children=list(lst); children.sort(key=lambda e:rid_to_num[e.attrib['{'+ns['r']+'}id']]); lst[:]=children; data=ET.tostring(root,encoding='utf-8',xml_declaration=True)
  dst.writestr(item,data)
os.replace(tmp,ppt)
