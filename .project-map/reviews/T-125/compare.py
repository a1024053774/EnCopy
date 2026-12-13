import os, pathlib, tempfile, subprocess as sp, shutil
with tempfile.TemporaryDirectory(prefix="encopy-compare-") as tmp:
    paths=[]
    for c in ('9f193e6','candidate'):
        d=pathlib.Path(tmp,c)
        d.mkdir()
        if c=='candidate':
            for name in ('Sources','scripts'):shutil.copytree(name,d/name)
        else:sp.run(['tar','-x','-C',d],input=sp.check_output(['git','archive',c,'Sources','scripts']),check=True)
        paths.append(str(d)+'.txt')
        shell=d/'scripts/perf.sh'
        shell.write_text(shell.read_text().replace("swiftc -module-name","swiftc -j 4 -module-name"))
        print(c,flush=True)
        env=dict(os.environ, OUT=paths[-1])
        env.pop('SDKROOT',None)
        sp.run(['bash','scripts/perf.sh','db','50000'],cwd=d,env=env,check=True)
    for f in paths: print(sum(1 for _ in open(f)))
    sp.run(['cmp',*paths],check=True)
    print('OUT identical')
