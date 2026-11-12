import json
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock

import pytest
from livekit.agents import Agent, llm

from agent_v2 import JobRuntime, TeacherAgent
from voice_contract_v2 import SetActiveQuest


def runtime(*, graph=True):
    ctx = MagicMock()
    ctx.room.local_participant.publish_data = AsyncMock()
    value = JobRuntime(ctx)
    value.cache_scope = object() if graph else None
    return value


@pytest.mark.asyncio
async def test_graph_llm_keeps_tool_calls_and_metadata_without_spoken_praise(
    monkeypatch,
):
    tool_call = llm.FunctionToolCall(
        name="complete_quest",
        arguments="{}",
        call_id="call-1",
        extra={"thought_signature": "preserved-signature"},
    )
    mixed = llm.ChatChunk(
        id="chunk-1",
        delta=llm.ChoiceDelta(content="Con giỏi quá!", tool_calls=[tool_call]),
    )

    async def generated(*_args):
        yield "Bạn Nam vui lắm đó."
        yield mixed

    monkeypatch.setattr(Agent.default, "llm_node", generated)
    agent = TeacherAgent(runtime())
    chunks = [chunk async for chunk in agent.llm_node(llm.ChatContext(), [], None)]

    assert len(chunks) == 1
    assert chunks[0].delta.content is None
    assert chunks[0].delta.tool_calls == [tool_call]
    assert chunks[0].delta.tool_calls[0].extra == tool_call.extra
    assert mixed.delta.content == "Con giỏi quá!", (
        "Do not mutate provider-owned chunks."
    )


@pytest.mark.asyncio
async def test_non_graph_llm_preserves_existing_speech(monkeypatch):
    async def generated(*_args):
        yield "Existing non-graph response"

    monkeypatch.setattr(Agent.default, "llm_node", generated)
    agent = TeacherAgent(runtime(graph=False))
    chunks = [chunk async for chunk in agent.llm_node(llm.ChatContext(), [], None)]
    assert chunks == ["Existing non-graph response"]


@pytest.mark.asyncio
async def test_graph_match_sends_completion_once_and_stops_tool_reply():
    value = runtime()
    value.voice_runtime.activate(SetActiveQuest("a", "Chào bạn Nam", ("Chào Nam",)))
    agent = TeacherAgent(value)
    agent.update_tools = AsyncMock()
    await agent.install_evaluation_tool("a")
    tool = agent.update_tools.call_args.args[0][0]

    for _ in range(2):
        with pytest.raises(llm.StopResponse):
            await tool(MagicMock())

    packets = [
        json.loads(call.args[0])
        for call in value.job_ctx.room.local_participant.publish_data.call_args_list
    ]
    assert [packet["event"] for packet in packets] == ["QUEST_MATCHED", "QUEST_STATUS"]
    assert packets[-1]["status"] == "MATCHED"


@pytest.mark.asyncio
async def test_stale_graph_tool_cannot_complete_new_quest_or_speak():
    value = runtime()
    agent = TeacherAgent(value)
    agent.update_tools = AsyncMock()
    value.voice_runtime.activate(SetActiveQuest("old", "Old quest", ()))
    await agent.install_evaluation_tool("old")
    old_tool = agent.update_tools.call_args.args[0][0]
    value.voice_runtime.activate(SetActiveQuest("new", "New quest", ()))

    with pytest.raises(llm.StopResponse):
        await old_tool(MagicMock())

    assert value.voice_runtime.can_continue("new")
    value.job_ctx.room.local_participant.publish_data.assert_not_awaited()


@pytest.mark.asyncio
async def test_graph_llm_filter_does_not_block_explicit_say_tts(monkeypatch):
    frame = SimpleNamespace(data=b"explicit-script-audio")

    async def generated(_agent, text, _settings):
        assert [part async for part in text] == ["Graph-controlled dialogue"]
        yield frame

    async def text():
        yield "Graph-controlled dialogue"

    monkeypatch.setattr(Agent.default, "tts_node", generated)
    agent = TeacherAgent(runtime())
    assert [part async for part in agent.tts_node(text(), None)] == [frame]
