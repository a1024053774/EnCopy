import tempfile, os, subprocess as sp, pathlib
with tempfile.TemporaryDirectory(prefix='encopy-review-') as tmp:
    for c in ('a16d26b','9f193e6'):
        d=pathlib.Path(tmp,c)
        d.mkdir()
        sp.run(['tar','-x','-C',d],input=sp.check_output(['git','archive',c,'Sources','scripts']), check=True)
        env=dict(os.environ, OUT=str(d)+'.txt')
        env.pop('SDKROOT', None)
        print(c,flush=True)
        sp.run(['bash','scripts/perf.sh','db','50000'],cwd=d,env=env,check=True)
    files=[str(pathlib.Path(tmp,c+'.txt')) for c in ('9f193e6','a16d26b')]
    sp.run(['wc','-l',*files])
    print('cmp:', sp.run(['cmp',*files]).returncode)
