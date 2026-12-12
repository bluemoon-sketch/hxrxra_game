"""Run a project-owned Blender Python file through the live Blender MCP."""
import asyncio, json, sys
from pathlib import Path
from mcp_probe import connection
async def main():
    path = str(Path(sys.argv[1]).resolve()).replace('\\', '/')
    code = f"exec(compile(open({path!r}, encoding='utf-8').read(), {path!r}, 'exec'))"
    async with connection('blender') as session:
        result = await session.call_tool('execute_blender_code', {'code': code, 'user_prompt': '이제 게임을 만들자. unity 에서 게임을 만들어줘. 별개로 호로라를 블랜더에서 머리카락 리깅해서 필요한 애니메이션은 블렌더에서 제작해줘. 건물 포함 필요 3D 리소스는 전부 블렌더에서 제작하는걸로.'})
        print(json.dumps(result.model_dump(mode='json'), ensure_ascii=False, indent=2))
asyncio.run(main())
