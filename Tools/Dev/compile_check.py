#!/usr/bin/env python3
"""Fast C# compile check without opening Unity.

    python Tools/Dev/compile_check.py

Copies the Unity-generated AshenOath.Runtime/Editor .csproj files into Temp/CompileCheck,
replaces their explicit <Compile> lists with globs (so newly added .cs files are included),
and runs `dotnet build`. Prints only errors and C# warnings. Requires the .csproj files that
Unity generates (run ContentBuilder.BuildAllBatch or open the project once).
"""
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Temp", "CompileCheck")

PROJECTS = {
    "AshenOath.Runtime.csproj": "Assets/Game/Scripts/**/*.cs",
    "AshenOath.Editor.csproj": "Assets/Game/Editor/**/*.cs",
}


def rewrite(name, glob):
    src = os.path.join(ROOT, name)
    if not os.path.exists(src):
        sys.exit(f"{name} not found - generate IDE projects first (ContentBuilder.BuildAllBatch).")
    text = open(src, encoding="utf-8-sig").read()
    text = re.sub(r'\s*<Compile Include="[^"]*"\s*/>', "", text)
    root_win = ROOT.replace("/", "\\")
    item = f'\n    <Compile Include="{root_win}\\{glob.replace("/", chr(92))}" />'
    text = text.replace("<ItemGroup>", "<ItemGroup>" + item, 1)
    # project references point at sibling csproj files: keep them inside the check folder
    text = re.sub(r'<ProjectReference Include="([^"]+)"', lambda m: f'<ProjectReference Include="{os.path.basename(m.group(1))}"', text)
    # relative hint paths (Library\ScriptAssemblies\...) must stay valid from the new folder
    text = re.sub(r"<HintPath>(?![A-Za-z]:)([^<]+)</HintPath>", lambda m: f"<HintPath>{root_win}\\{m.group(1)}</HintPath>", text)
    out_path = f"<OutputPath>{OUT}\\bin\\</OutputPath>"
    text = re.sub(r"<OutputPath>[^<]*</OutputPath>", lambda m: out_path, text)
    os.makedirs(OUT, exist_ok=True)
    open(os.path.join(OUT, name), "w", encoding="utf-8").write(text)


def main():
    for name, glob in PROJECTS.items():
        rewrite(name, glob)
    proc = subprocess.run(["dotnet", "build", os.path.join(OUT, "AshenOath.Editor.csproj"), "-nologo", "-v", "q",
                           "-clp:NoSummary"], capture_output=True, text=True, cwd=OUT)
    lines = [l for l in (proc.stdout + proc.stderr).splitlines() if ("error" in l or "warning CS" in l) and "CS0649" not in l]
    seen = set()
    for l in lines:
        l = l.replace(ROOT + "\\", "").replace(ROOT.replace("/", "\\") + "\\", "")
        if l not in seen:
            seen.add(l)
            print(l)
    errors = sum(1 for l in seen if " error " in l)
    print(f"compile_check: {'OK' if proc.returncode == 0 else 'FAILED'} ({errors} errors)")
    return proc.returncode


if __name__ == "__main__":
    sys.exit(main())
