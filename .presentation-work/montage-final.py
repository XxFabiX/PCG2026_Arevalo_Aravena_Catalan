from PIL import Image,ImageDraw
import glob
files=glob.glob(r'.presentation-work/rendered-final/slide-*.png')
thumbs=[]
for i,f in enumerate(files):
 im=Image.open(f).convert('RGB'); im.thumbnail((384,216)); canvas=Image.new('RGB',(400,244),'white'); canvas.paste(im,((400-im.width)//2,8)); ImageDraw.Draw(canvas).text((12,224),f'Slide {i+1}',fill='black'); thumbs.append(canvas)
out=Image.new('RGB',(1200,976),(230,230,230))
for i,im in enumerate(thumbs): out.paste(im,((i%3)*400,(i//3)*244))
out.save(r'.presentation-work/montage-final.png')

