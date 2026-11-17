Generator for database/scripts/ops/LiveDB_Update_20261116_116 (migration 116, company-managed sections).
Run: python3 gen.py <repo root>. It rewrites the kit .sql files (README_RUN_ORDER.txt is hand-written)
and refuses console-unsafe text (less-than followed by a letter, ampersand-hash, GO).
Step 03c (unit names, all companies) and its 02c / 04c / 99c come from roomnames.py.
Variants: LIVE_NIS_org21 (live ids), LOCAL_NIS_org21, LOCAL_TESTWF_org13, SIM_LIVE_PATH_org21 (scratch only).
KEEP_UNITS / KEEP / not_kept() in common.py: Test-WF org 13 units 1611 / 1613 / 1614 / 1615 (exact Id + company + name) that every step leaves untouched (Allan 2026-11-16 13:53 EAT).
