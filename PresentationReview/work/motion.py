from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import posixpath
import re
from lxml import etree
from docx import Document

P = 'http://schemas.openxmlformats.org/presentationml/2006/main'
A = 'http://schemas.openxmlformats.org/drawingml/2006/main'
R = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'
REL = 'http://schemas.openxmlformats.org/package/2006/relationships'
Q = lambda ns, tag: f'{{{ns}}}{tag}'
def add(parent, tag, **attrs):
    return etree.SubElement(parent, Q(P,tag), attrs)
def xml(x):
    return etree.tostring(x, encoding='UTF-8', xml_declaration=True, standalone=True)

from itertools import count
with ZipFile('work/base.pptx') as f: parts={k:f.read(k) for k in f.namelist()}
total=links=0
for i in range(1,12):
 name=f'ppt/slides/slide{i}.xml'
 rel=f'ppt/slides/_rels/slide{i}.xml.rels'
 r=etree.fromstring(parts[name]);rr=etree.fromstring(parts[rel])
 tr=add(r,'transition',spd='fast',advClick='1')
 if i in [3,7,10]:add(tr,'push',dir='l')
 else:add(tr,'fade')
 t=add(r,'timing')
 ids=count(1)
 def ct(parent,**kw):return add(parent,'cTn',id=str(next(ids)),**kw)
 def par(parent,delay,**kw):
  v=ct(add(parent,'par'),fill='hold',**kw)
  add(add(v,'stCondLst'),'cond',delay=str(delay))
  return add(v,'childTnLst')
 root=ct(add(add(t,'tnLst'),'par'),dur='indefinite',restart='never',nodeType='tmRoot')
 seq=add(add(root,'childTnLst'),'seq',concurrent='1',nextAc='seek')
 main=add(ct(seq,dur='indefinite',nodeType='mainSeq'),'childTnLst')
 groups={}
 for el in r.iter(Q(P,'cNvPr')):
  n=el.get('name',''); target=el.get('id')
  if n.startswith('jump-'):
   d=int(n.split('-')[1]); rid='rIdNav'+str(links)
   etree.SubElement(rr,Q(REL,'Relationship'),Id=rid,Type=R+'/slide',Target='slide%d.xml'%d)
   etree.SubElement(el,Q(A,'hlinkClick'),{Q(R,'id'):rid,'action':'ppaction://hlinksldjump'})
   links+=1
   continue
  if n.startswith('Scene') or n=='' or target=='1':continue
  stage=int(n[-1])-1 if i==7 and n.startswith(('Stage ','Action ','Response ')) else 0
  groups.setdefault(stage,[]).append((n,target))
 for step,items in sorted(groups.items()):
  outer=par(main,'indefinite' if step else '0')
  inner=par(outer,0)
  for j,(n,target) in enumerate(items):
   delay=0 if j==0 else (j*65 if i==7 else j*130)
   fx=par(inner,delay,presetID='10',presetClass='entr',presetSubtype='0',nodeType='clickEffect' if step and not j else 'withEffect')
   show=add(fx,'set');bh=add(show,'cBhvr');ct(bh,dur='1',fill='hold')
   add(add(bh,'tgtEl'),'spTgt',spid=target)
   add(add(bh,'attrNameLst'),'attrName').text='style.visibility'
   add(add(show,'to'),'strVal',val='visible')
   bh=add(add(fx,'animEffect',transition='in',filter='fade'),'cBhvr')
   ct(bh,dur='410',fill='hold');add(add(bh,'tgtEl'),'spTgt',spid=target)
   total+=1
 for tag,evt in [('prevCondLst','onPrev'),('nextCondLst','onNext')]:
  add(add(add(seq,tag),'cond',evt=evt,delay='0'),'tgtEl').append(etree.Element(Q(P,'sldTgt')))
 ext=r.find(Q(P,'extLst'))
 if ext is not None:ext.addprevious(tr);ext.addprevious(t)
 parts[name]=xml(r);parts[rel]=xml(rr)
 notes=etree.fromstring(parts[f'ppt/notesSlides/notesSlide{i}.xml'])
 assert len(notes.findall('.//'+Q(A,'buChar')))>=2
 assert all(k in ''.join(notes.itertext()) for k in ('Notes','Sources'))
 print(i,[n for l in groups.values() for n,v in l])
with ZipFile('work/animated.pptx','w',ZIP_DEFLATED) as z:
 for k,v in parts.items(): z.writestr(k,v)
print(total,links)
