"""Check both SectionFilm profiles without rendering or writing production recipes."""
import json
import os
from pathlib import Path
import subprocess
import sys
import shutil
import uuid

ROOT = Path(__file__).resolve().parents[1]
STUDY = ROOT / 'studies/SectionFilm'


def check():
    sys.path.insert(0, str(STUDY))
    import plan
    plan.RECIPES = ROOT / 'runs' / ('check-plan-' + uuid.uuid4().hex)
    plan.RECIPES.mkdir(parents=True)
    try:
        plan.build()
        import edit
        from captions import reading

        assert len(plan.PLANS) == 22
        assert sum(map(edit.span, edit.KEYS)) == plan.END == 10039 * plan.SCALE
        for index, key in enumerate(edit.KEYS[1:]):
            name = edit.label(key) + '.section.json'
            approved = json.loads((STUDY / 'recipes' / name).read_text(encoding='utf-8'))
            take = edit.recipe(key)
            assert edit.start(key) + plan.FADE // 2 == plan.cuts()[index]
            assert take['frames'] - 1 == (approved['frames'] - 1) * plan.SCALE
            assert take['flight'] == approved['flight'] and take['to'] == approved['to']
            if plan.SCALE == 1:
                assert take == approved, name
            for i in range(approved['frames']):
                assert reading(take, i * plan.SCALE) == reading(approved, i), (name, i)
            assert reading(take, take['frames']) == reading(approved, approved['frames'] - 1)
        print(plan.PROFILE, plan.END, 'frames. All cuts, paths and live readings match.')
    finally:
        shutil.rmtree(plan.RECIPES)


if __name__ == '__main__':
    if '--profile' in sys.argv:
        check()
    else:
        for profile in ('1080p30', '4k60'):
            subprocess.run([sys.executable, __file__, '--profile'], check=True,
                           env=dict(os.environ, SECTION_FILM_PROFILE=profile))
