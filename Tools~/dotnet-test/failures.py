import sys, os, xml.etree.ElementTree as ET
ns = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
p = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'TestResults', 'r.trx')
r = ET.parse(p).getroot()
n = f = sk = 0
for u in r.iterfind('.//t:UnitTestResult', ns):
    n += 1
    out = u.get('outcome')
    if out == 'NotExecuted':
        sk += 1
    elif out != 'Passed':
        f += 1
        m = u.find('.//t:Message', ns)
        print(u.get('testName'), '::', (m.text if m is not None else '')[:800]); print()
print(f'{n} results, {f} failed, {sk} skipped')
