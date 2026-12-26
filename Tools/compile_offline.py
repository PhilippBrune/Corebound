# python Tools/compile_offline.py <project or worktree folder>: compiles game and editor code with Unity's csc, no Editor needed
# (the .rsp files come from the last Editor compile of this project; Netcode's IL step does not run here).
import os,re,subprocess,sys,glob
M=os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace("\\","/"); W=os.path.abspath(sys.argv[1]).replace("\\","/")
E="C:/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Data"
O=M+"/Temp/OfflineCompile/"+os.path.basename(W); os.makedirs(O,exist_ok=True)
D=M+"/Library/Bee/artifacts/1900b0aE.dag/"
allcs=[p.replace("\\","/") for p in glob.glob(W+"/Assets/**/*.cs",recursive=True)]
def comp(a,ed):
    out=[]
    for l in open(D+a+".rsp",encoding="utf-8"):
        l=l.strip()
        if re.match(r'^"?Assets/.*\.cs"?$',l): continue
        if l.startswith("-out:"): l=f'-out:"{O}/{a}.dll"'
        elif l.startswith("-refout:"): l=f'-refout:"{O}/{a}.ref.dll"'
        elif "Assembly-CSharp.ref.dll" in l: l=f'-r:"{O}/Assembly-CSharp.ref.dll"'
        elif "-analyzer" in l: continue
        else: l=re.sub(r'(["=:])(Library|Packages|Assets)/',lambda m:m[1]+M+"/"+m[2]+"/",l)
        out.append(l)
    out+=[f'"{c}"' for c in allcs if ("/Editor/" in c[len(W):])==ed]
    r=f"{O}/{a}.rsp"; open(r,"w",encoding="utf-8").write("\n".join(out))
    p=subprocess.run(["dotnet",E+"/DotNetSdkRoslyn/csc.dll","/noconfig","@"+r],capture_output=True,text=True,encoding="utf-8",cwd=W)
    errs=[l for l in p.stdout.splitlines()+p.stderr.splitlines() if "error" in l]
    print(a,"OK" if p.returncode==0 else "FAILED"); print("\n".join(errs[:30])) if errs else None
    return p.returncode
sys.exit(comp("Assembly-CSharp",False) or comp("Assembly-CSharp-Editor",True))
