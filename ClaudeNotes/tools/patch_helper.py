import sys
root=sys.argv[1]
def patch(f,reps):
    b=open(root+'/'+f,'rb').read();crlf=b'\r\n' in b;s=b.decode('utf-8').replace('\r\n','\n')
    for a,c in reps:
        assert s.count(a)==1,(f,s.count(a),a);s=s.replace(a,c)
    if crlf:s=s.replace('\n','\r\n')
    open(root+'/'+f,'wb').write(s.encode('utf-8'))
