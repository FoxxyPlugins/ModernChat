#!/usr/bin/env python3
"""Makes ModernChat.Core/Data/words.txt from two npm packages that carry the SCOWL word lists.
Usage: words.py <dictionary-en/package> <wordlist-english/package> <words.txt>"""
import json, os, re, sys

hunspell, scowl, out = sys.argv[1:]
rules = {}
with open(f"{hunspell}/index.aff", encoding="utf-8") as f:
    for line in f:
        p = line.split()
        if len(p) >= 5 and p[0] in ("SFX", "PFX"):
            strip, add = ("" if x == "0" else x for x in p[2:4])
            rules.setdefault(p[1], []).append((p[0], strip, add.split("/")[0], p[4]))
cross = {"A", "I", "U", "C", "E", "F", "K"}

def apply(word, flag):
    for kind, strip, add, when in rules.get(flag, []):
        if kind == "PFX" and re.match(when, word):
            yield add + word[len(strip):]
        elif kind == "SFX" and re.search(f"(?:{when})$", word) and word.endswith(strip):
            yield word[:len(word) - len(strip)] + add

words, silent = set(), set()
with open(f"{hunspell}/index.dic", encoding="utf-8") as f:
    next(f)
    for line in f:
        word, _, flags = line.strip().partition("/")
        # Possessives are left to the program.
        flags = flags.replace("M", "")
        forms = {word}
        for flag in set(flags) - cross:
            forms.update(apply(word, flag))
        for flag in set(flags) & cross:
            for form in list(forms):
                forms.update(apply(form, flag))
        (silent if "!" in flags else words).update(forms)

common = [[], [], [], []]
for level, group in ((10, 0), (20, 1), (35, 2), (50, 3)):
    for kind in ("english", "american", "british"):
        path = f"{scowl}/{kind}-words-{level}.json"
        with open(path, encoding="utf-8") as f:
            # British spellings are right too, but come after the American ones.
            common[max(group, 2) if kind == "british" else group] += json.load(f)

# These lists leave out don't and we'll, which are as common as words get.
common[0] += [w for w in words if re.search(r"(n't|'ll|'re|'ve|'m|'d)$", w)]
ok = re.compile(r"[^\W\d_]+(?:'[^\W\d_]+)*")
seen, groups = set(), []
for group in common + [words]:
    keep = sorted({w for w in group if ok.fullmatch(w) and not w.endswith("'s")} - seen - silent)
    # A lone letter is no word, apart from these.
    keep = [w for w in keep if len(w) > 1 or w in "aI"]
    seen.update(keep)
    groups.append(keep)
groups.append(sorted(w for w in silent if ok.fullmatch(w)))
# From the most common words to the rarest, then those that are never offered. A blank line in between.
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n\n".join("\n".join(g) for g in groups) + "\n")
print([len(g) for g in groups], os.path.getsize(out))
