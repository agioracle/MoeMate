"""Assemble a local SDK preview, then run the printed quick start in an empty directory."""
from pathlib import Path
import argparse,json,os,shlex,subprocess,sys,tempfile,zipfile
os.chdir(Path(__file__).resolve().parents[1])
cli=argparse.ArgumentParser(description=__doc__);cli.add_argument('--output',type=Path,default=Path('Builds/MoeMate-Creator.zip'));target=cli.parse_args().output
target.parent.mkdir(exist_ok=True,parents=True)
with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED) as z:
    def add(file,name=None):
        file=Path(file);assert file.is_file() and not file.is_symlink(),file
        info=zipfile.ZipInfo(str(name or file));info.external_attr=0o100644<<16
        z.writestr(info,file.read_bytes(),zipfile.ZIP_DEFLATED)
    add('Docs/Creator.md','README.md')
    add('Tools/moepack.py')
    add('LICENSE')
    for folder in ['Assets/MoeMate/Creator/Editor','Samples/Props','Samples/Clothing','Samples/Motions','Samples/Voice']:
        for file in sorted(Path(folder).rglob('*')):
            if file.is_file() and file.suffix in ('.cs','.asmdef','.glb','.json','.vrma','.meta'):add(file)
with tempfile.TemporaryDirectory() as tmp:
    with zipfile.ZipFile(target) as z:z.extractall(tmp)
    doc=(Path(tmp)/'README.md').read_text()
    lines=doc.split('```sh\n')[1].split('```')[0].splitlines()
    assert len(lines)==5
    for line in lines:
        args=shlex.split(line)
        assert args[:2]==['python3','Tools/moepack.py']
        subprocess.run([sys.executable,'-I','-B',*args[1:]],cwd=tmp,check=True,stdout=subprocess.PIPE)
    row=json.loads((Path(tmp)/'LibraryTest/catalog.json').read_text())['packs'][0]
    assert row['enabled'] and row['id']=='demo.ring'
    assert (Path(tmp)/'ring.svg').stat().st_size>200
    print('PASS extracted Creator SDK quick start, five commands and isolated catalog')
