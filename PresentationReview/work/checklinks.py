from zipfile import ZipFile
from lxml import etree as e
z=ZipFile('outputs/ARVR Virtual Explorer.pptx')
assert not z.testzip()
for i in range(1,12):
 s=e.fromstring(z.read(f'ppt/slides/slide{i}.xml'))
 ids={x.get('id') for x in s.findall('.//{*}cNvPr')}
 assert all(x.get('spid') in ids for x in s.findall('.//{*}spTgt'))
 rels={x.get('Id'):x.get('Target') for x in e.fromstring(z.read(f'ppt/slides/_rels/slide{i}.xml.rels'))}
 for x in s.findall('.//{*}hlinkClick'):
  assert 'ppt/slides/'+rels[x.get('{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id')] in z.namelist()
 assert s.find('{*}transition') is not None
print('OK')
