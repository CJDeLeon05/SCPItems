"""Thunderstore's README can't see the repository's files: write the package README from the repository's, with the
pictures pointing at where the repository is hosted.
python package_readme.py <raw files base URL, e.g. https://raw.githubusercontent.com/<owner>/<repo>/main>"""
import os, re, sys
base = sys.argv[1].rstrip("/")
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
s = open(os.path.join(root, "README.md"), encoding="utf-8").read()
s = re.sub(r'<img src="package/SCPItems/icon.png"[^>]*>\n\n', "", s)
s = re.sub(r"\n## Building\n.*?(?=\n## )", "\n", s, flags=re.S)                       # for the repository only
s = s.replace('src="docs/images/', f'src="{base}/docs/images/').replace("(CREDITS.md)", f"({base}/CREDITS.md)")
open(os.path.join(root, "package", "SCPItems", "README.md"), "w", encoding="utf-8").write(s)
print("written")
