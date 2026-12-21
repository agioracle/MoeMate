#!/usr/bin/env python3
"""Offline catalog and optional signed folder sources. Does not contact Steam."""
import argparse,fcntl,json,os,re,subprocess,sys,tempfile
from pathlib import Path
from typing import Protocol
import moepack as packs
from moepack import require
from signed_data import sign,verify,fingerprint

DOMAIN='org.moemate.content.v1'
class Entitlements(Protocol):
    def allows(self,item,action):...

class LocalOnly:
    def allows(self,item,action):
        return item.get('access')=='local' and action in ('read','subscribe','update')

def publish(source,path,key,trust):
    source.mkdir(exist_ok=True,parents=True)
    with (source/'publish.lock').open('a') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX)
        index=source/'index.json'
        state=verify(index,trust,DOMAIN) if index.exists() else dict(domain=DOMAIN,items={})
        require(path.stat().st_size<=packs.LIMIT+1048576,'too large')
        raw=path.read_bytes()
        with tempfile.TemporaryDirectory() as td:
            snapshot=Path(td)/'incoming.moepack'
            snapshot.write_bytes(raw)
            m,_,_=packs.checked(snapshot)
        old=state['items'].get(m['id'])
        if old:require(old['kind']==m['kind'] and packs.version(m['version'])>packs.version(old['version']),'duplicate or older item')
        sha=packs.digest(raw)
        state['items'][m['id']]=dict(id=m['id'],kind=m['kind'],version=m['version'],author=m['author'],
            license=m['license'],source=m['source'],hash=sha,access='local')
        with tempfile.TemporaryDirectory() as td:
            new=Path(td)/'signed.json'
            sign(new,state,key);verify(new,trust,DOMAIN)
            packs.atomic(source/(sha+'.moepack'),raw)
            packs.atomic(index,new.read_bytes())
        print('Uploaded',m['id'],m['version'],'100%')

def fetch(args,provider:Entitlements):
    root=args.root
    state=verify(args.source/'index.json',args.trust,DOMAIN)
    rows=state['items']
    if args.cmd=='search':
        for m in rows.values():
            if provider.allows(m,'read') and args.query.casefold() in ' '.join(m.values()).casefold():
                print(json.dumps(m,ensure_ascii=False))
        return
    name=args.item
    m=rows[name]
    require(name==m['id'] and provider.allows(m,args.cmd),'no entitlement')
    require(re.fullmatch('[a-f0-9]{64}',m['hash']),'bad object name')
    root.mkdir(exist_ok=True,parents=True)
    with (root/'lock').open('a') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX)
        db=root/'catalog.json'
        local=packs.parse(db.read_bytes()) if db.exists() else {}
        source=dict(path=str(args.source.resolve()),key=fingerprint(args.trust))
        if args.cmd=='update':
            require(local.get('subscriptions',{}).get(name)==source,'not subscribed to this publisher')
        path=args.source/(m['hash']+'.moepack')
        require(path.is_file() and not path.is_symlink() and path.stat().st_size<=packs.LIMIT+1048576,'content unavailable')
        raw=path.read_bytes()
        require(packs.digest(raw)==m['hash'],'content digest mismatch')
        with tempfile.TemporaryDirectory() as td:
            temp=Path(td)/'download.moepack'
            temp.write_bytes(raw)
            actual,_,_=packs.checked(temp)
            require(all(m[k]==actual[k] for k in ('kind','version','id','author','license','source')),'item mismatch')
            packs.catalog(root,argparse.Namespace(action='install' if args.cmd=='subscribe' else 'update',
                target=temp,grant=args.grant,subscription=source))

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--root',type=Path,default=packs.ROOT)
    cli.add_argument('--source',type=Path,required=True)
    cli.add_argument('--trust',type=Path,required=True)
    sub=cli.add_subparsers(dest='cmd',required=True)
    p=sub.add_parser('upload')
    p.add_argument('pack',type=Path)
    p.add_argument('--sign',type=Path,required=True)
    p.add_argument('--rights-confirmed',action='store_true',required=True)
    sub.add_parser('search').add_argument('query',nargs='?',default='')
    for command in ('subscribe','update'):
        p=sub.add_parser(command)
        p.add_argument('item')
        p.add_argument('--grant',required=True,choices=packs.EXT)
    args=cli.parse_args()
    if args.cmd=='upload':publish(args.source,args.pack,args.sign,args.trust)
    else:fetch(args,LocalOnly())

if __name__=='__main__':
    try:main()
    except Exception as e:sys.exit('Rejected: '+str(e))
