import sys,re,xml.etree.ElementTree as ET
r=ET.parse(sys.argv[1]).getroot(); ns='{'+r.tag.split('}')[0][1:]+'}'
rows=[]
for e in r.iter(ns+'UnitTestResult'):
    n=e.get('testName'); live=n.startswith('Bytex.Adapters.Tests.Live.')
    m=re.search(r'family: "([a-z0-9-]+)"',n); fam=m.group(1) if m else ''
    h,mi,s=e.get('duration','0:0:0').split(':'); sec=int(h)*3600+int(mi)*60+float(s)
    msg=''
    mm=e.find(f'{ns}Output/{ns}ErrorInfo/{ns}Message')
    if e.get('outcome')!='Passed' and mm is not None: msg=re.sub(r'\s+',' ',mm.text or '').strip()[:200].replace('|','\\|')
    rows.append(dict(live=live,fam=fam,ven=fam.split('-')[0].upper(),out=e.get('outcome'),sec=sec,err=msg))
L=[x for x in rows if x['live']]; O=[x for x in rows if not x['live']]
print(f"Selected {len(rows)} tests: {len(L)} live venue checks (Bytex.Adapters.Tests.Live.*), {len(O)} other tests matched by the filter.")
print(f"Live: {sum(x['out']=='Passed' for x in L)} passed, {sum(x['out']=='Failed' for x in L)} failed, {sum(x['out'] not in ('Passed','Failed') for x in L)} not run. Other: {sum(x['out']=='Passed' for x in O)} passed, {sum(x['out']=='Failed' for x in O)} failed.")
print("\n| Venue | Family | Checks | Passed | Failed | Slowest | First error |\n|---|---|---:|---:|---:|---:|---|")
for f in sorted({x['fam'] for x in L}, key=lambda f:(f.split('-')[0],f)):
    g=[x for x in L if x['fam']==f]; fe=next((x['err'] for x in g if x['out']!='Passed'),'')
    print(f"| {g[0]['ven']} | {f} | {len(g)} | {sum(x['out']=='Passed' for x in g)} | {sum(x['out']=='Failed' for x in g)} | {max(x['sec'] for x in g):.1f} s | {fe} |")
print("\n| Venue | Checks | Passed | Failed | Time in checks |\n|---|---:|---:|---:|---:|")
for v in sorted({x['ven'] for x in L}):
    g=[x for x in L if x['ven']==v]
    print(f"| {v} | {len(g)} | {sum(x['out']=='Passed' for x in g)} | {sum(x['out']=='Failed' for x in g)} | {sum(x['sec'] for x in g):.1f} s |")
