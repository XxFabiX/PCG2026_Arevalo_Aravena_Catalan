from zipfile import ZipFile, ZIP_DEFLATED
from xml.etree import ElementTree as ET
from pathlib import Path
import tempfile, os
ppt=Path(r'output/presentations/Presentacion_PCG_Unidad_III.pptx')
ns={'p':'http://schemas.openxmlformats.org/presentationml/2006/main'}
fd,tmp=tempfile.mkstemp(suffix='.pptx',dir=ppt.parent); os.close(fd)
with ZipFile(ppt,'r') as src, ZipFile(tmp,'w',ZIP_DEFLATED) as dst:
 for item in src.infolist():
  data=src.read(item.filename)
  if item.filename=='ppt/presentation.xml':
   root=ET.fromstring(data); lst=root.find('p:sldIdLst',ns); children=list(lst)
   if len(children)==12: lst[:]=[children[0],*reversed(children[1:])]
   data=ET.tostring(root,encoding='utf-8',xml_declaration=True)
  dst.writestr(item,data)
os.replace(tmp,ppt)
