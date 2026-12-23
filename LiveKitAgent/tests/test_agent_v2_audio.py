import asyncio
import json
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import ANY, AsyncMock, MagicMock

import pytest
from livekit import rtc
from livekit.plugins import google

import agent_v2


class Room(rtc.EventEmitter):
    def __init__(self, *participants):
        super().__init__()
        self.name = "voice-test-room"
        self.remote_participants = {p.identity: p for p in participants}
        self.local_participant = SimpleNamespace(publish_data=AsyncMock())


def participant(
    identity,
    kind=rtc.ParticipantKind.PARTICIPANT_KIND_STANDARD,
    *,
    metadata=None,
    sid=None,
):
    return SimpleNamespace(
        identity=identity, kind=kind, attributes={}, metadata=metadata, sid=sid
    )


def scoped_metadata(
    role, *, runtime="quiz", session_id="voice-test-room", host_id="host-1"
):
    return json.dumps(
        {
            "participant_role": role,
            "lesson_runtime": runtime,
            "session_id": session_id,
            "host_id": host_id,
        }
    )


@pytest.fixture
def session(monkeypatch):
    monkeypatch.setenv("GOOGLE_API_KEY", "test-key")
    monkeypatch.setenv("GOOGLE_APPLICATION_CREDENTIALS", str(Path(__file__)))
    for name in ("STT", "LLM", "TTS"):
        monkeypatch.setattr(agent_v2.google, name, MagicMock())
    value = MagicMock()
    value.start = AsyncMock()
    monkeypatch.setattr(agent_v2, "AgentSession", MagicMock(return_value=value))
    return value


def context(room):
    return SimpleNamespace(
        room=room,
        connect=AsyncMock(),
        proc=SimpleNamespace(userdata={"vad": object()}),
    )


@pytest.mark.asyncio
async def test_entrypoint_logs_safe_snapshot_failure_with_session_and_timing(
    session, monkeypatch, caplog
):
    room = Room(
        participant("vr_1234", metadata=json.dumps({"tts_cache_schema_version": 1}))
    )
    room.disconnect = AsyncMock()
    client = MagicMock()
    client.get_session_scope.side_effect = agent_v2.CacheServiceError(
        "session snapshot unavailable http_status=403 backend_code=SESSION_NOT_ACTIVE"
    )
    monkeypatch.setattr(agent_v2, "TtsCacheClientV1", lambda: client)

    await agent_v2.entrypoint(context(room))

    assert "session=voice-test-room" in caplog.text
    assert "stage=session_snapshot" in caplog.text
    assert "elapsed_ms=" in caplog.text
    assert "http_status=403 backend_code=SESSION_NOT_ACTIVE" in caplog.text
    session.start.assert_not_awaited()
    room.disconnect.assert_awaited_once()
    packets = [
        json.loads(call.args[0])
        for call in room.local_participant.publish_data.call_args_list
    ]
    assert any(p.get("reason") == "tts_session_snapshot_unavailable" for p in packets)


@pytest.mark.asyncio
@pytest.mark.parametrize(
    "profile",
    [
        agent_v2.DEFAULT_VOICE_PROFILE,
        agent_v2.VoiceProfile(voice_name="vi-VN-Chirp3-HD-Puck", speaking_rate=0.85),
    ],
    ids=["current-default", "changed-default"],
)
async def test_entrypoint_initializes_tts_from_default_voice_profile(
    session, monkeypatch, profile
):
    monkeypatch.setattr(agent_v2, "DEFAULT_VOICE_PROFILE", profile)
    room = Room(participant("vr_509521"))

    await agent_v2.entrypoint(context(room))

    agent_v2.google.TTS.assert_called_once_with(
        language="vi-VN",
        voice_name=profile.voice_name,
        speaking_rate=profile.speaking_rate,
        audio_encoding=agent_v2.gcp_tts.AudioEncoding.OGG_OPUS,
        sample_rate=24000,
        use_streaming=True,
    )


@pytest.mark.asyncio
async def test_entrypoint_links_unity_when_dashboard_joined_first(session):
    room = Room(participant("expert_first"), participant("vr_509521"))

    await agent_v2.entrypoint(context(room))

    options = session.start.call_args.kwargs.get("room_options")
    assert options is not None, "The session must explicitly select Unity audio"
    assert options.participant_identity == "vr_509521"
    assert not room._events.get("participant_connected")


@pytest.mark.asyncio
async def test_entrypoint_waits_for_unity_instead_of_listening_to_dashboard(session):
    room = Room(participant("expert_first"))
    task = asyncio.create_task(agent_v2.entrypoint(context(room)))
    try:
        await asyncio.sleep(0)
        assert not task.done(), (
            "A dashboard participant must not start the voice session"
        )
        assert session.start.await_count == 0

        unity = participant("vr_later")
        room.remote_participants[unity.identity] = unity
        room.emit("participant_connected", unity)
        await asyncio.wait_for(task, timeout=1)

        assert (
            session.start.call_args.kwargs["room_options"].participant_identity
            == "vr_later"
        )
        assert not room._events.get("participant_connected")
    finally:
        if not task.done():
            task.cancel()
            await asyncio.gather(task, return_exceptions=True)


@pytest.mark.asyncio
async def test_cancelling_unity_wait_removes_listener(session):
    room = Room(participant("expert_first"))
    task = asyncio.create_task(agent_v2.entrypoint(context(room)))
    await asyncio.sleep(0)
    task.cancel()

    with pytest.raises(asyncio.CancelledError):
        await task

    assert not room._events.get("participant_connected")
    assert session.start.await_count == 0


@pytest.mark.parametrize("npc_binding_id", ["teacher-npc", "peer-npc"])
def test_voice_switch_preserves_language_for_google_synthesis(npc_binding_id):
    # Use the actual plugin: a mock missed update_options replacing the voice params.
    tts = google.TTS(language="vi-VN", voice_name="vi-VN-Chirp3-HD-Aoede")

    agent_v2._apply_voice_profile(
        SimpleNamespace(tts=tts), agent_v2.DEFAULT_VOICE_PROFILES[npc_binding_id]
    )

    assert tts._opts.voice.language_code == "vi-VN"
    assert tts._opts.voice.name == (
        "vi-VN-Chirp3-HD-Aoede"
        if npc_binding_id == "teacher-npc"
        else "vi-VN-Chirp3-HD-Puck"
    )


@pytest.mark.asyncio
async def test_dashboard_packets_do_not_queue_while_waiting_for_unity(
    session, monkeypatch
):
    expert = participant("expert_first")
    room = Room(expert)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)
    task = asyncio.create_task(agent_v2.entrypoint(ctx))
    try:
        await asyncio.sleep(0)
        room.emit(
            "data_received",
            SimpleNamespace(
                participant=expert, topic="", data=b'{"event":"VERBAL_HINT"}'
            ),
        )
        await asyncio.sleep(0)
        assert not runtime.background_tasks
    finally:
        task.cancel()
        await asyncio.gather(task, return_exceptions=True)
        pending = tuple(runtime.background_tasks)
        for packet_task in pending:
            packet_task.cancel()
        await asyncio.gather(*pending, return_exceptions=True)
    assert not room._events.get("data_received")


@pytest.mark.asyncio
async def test_failed_start_removes_data_listener_and_cancels_queued_unity_packets(
    session, monkeypatch
):
    unity = participant("vr_509521")
    room = Room(unity)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)

    async def failed_start(**kwargs):
        room.emit(
            "data_received",
            SimpleNamespace(participant=unity, topic=agent_v2.VOICE_TOPIC, data=b"{}"),
        )
        await asyncio.sleep(0)
        raise RuntimeError("session startup failed")

    session.start.side_effect = failed_start
    try:
        with pytest.raises(RuntimeError, match="session startup failed"):
            await agent_v2.entrypoint(ctx)
        assert not room._events.get("data_received")
        assert not runtime.background_tasks
    finally:
        pending = tuple(runtime.background_tasks)
        for packet_task in pending:
            packet_task.cancel()
        await asyncio.gather(*pending, return_exceptions=True)


@pytest.mark.asyncio
async def test_unity_quest_packet_received_during_start_is_processed_after_ready(
    session, monkeypatch
):
    unity = participant("vr_509521")
    room = Room(unity)
    process_packet = AsyncMock()
    monkeypatch.setattr(agent_v2, "_process_data_packet", process_packet)
    payload = b'{"event":"SET_ACTIVE_QUEST"}'

    async def start_with_packet(**kwargs):
        room.emit(
            "data_received",
            SimpleNamespace(
                participant=unity, topic=agent_v2.VOICE_TOPIC, data=payload
            ),
        )
        await asyncio.sleep(0)
        assert process_packet.await_count == 0

    session.start.side_effect = start_with_packet
    await agent_v2.entrypoint(context(room))
    await asyncio.sleep(0)

    assert process_packet.await_count == 1
    assert process_packet.call_args.args[-2:] == (agent_v2.VOICE_TOPIC, payload)


@pytest.mark.asyncio
async def test_authorized_teacher_reaches_only_shared_speech_handler(
    session, monkeypatch
):
    unity = participant("vr_509521", metadata=scoped_metadata("vr"), sid="vr-sid")
    teacher = participant(
        "teacher-1", metadata=scoped_metadata("teacher"), sid="teacher-sid"
    )
    room = Room(unity, teacher)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)
    process_packet = AsyncMock()
    monkeypatch.setattr(agent_v2, "_process_data_packet", process_packet)
    session.say = AsyncMock()

    await agent_v2.entrypoint(ctx)
    room.emit(
        "data_received",
        SimpleNamespace(
            participant=teacher,
            topic="",
            data=b'{"event":"SPEAK_SCRIPT","text":"  Hello child.  "}',
        ),
    )
    await asyncio.gather(*tuple(runtime.background_tasks))

    session.say.assert_awaited_once_with("Hello child.", allow_interruptions=True)
    process_packet.assert_not_awaited()


@pytest.mark.asyncio
async def test_teacher_quest_and_cache_packets_never_bypass_paired_vr_guard(
    session, monkeypatch
):
    unity = participant("vr_509521", metadata=scoped_metadata("vr"))
    teacher = participant("teacher-1", metadata=scoped_metadata("teacher"))
    room = Room(unity, teacher)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)
    process_packet = AsyncMock()
    monkeypatch.setattr(agent_v2, "_process_data_packet", process_packet)
    session.say = AsyncMock()

    await agent_v2.entrypoint(ctx)
    for topic, payload in (
        (agent_v2.VOICE_TOPIC, b'{"event":"SET_ACTIVE_QUEST"}'),
        (agent_v2.CACHE_TOPIC, b'{"event":"FIXED_AUDIO_RECONCILE"}'),
    ):
        room.emit(
            "data_received",
            SimpleNamespace(participant=teacher, topic=topic, data=payload),
        )
    await asyncio.gather(*tuple(runtime.background_tasks))

    process_packet.assert_not_awaited()
    session.say.assert_not_awaited()
    assert runtime.voice_runtime.active_activation_id is None


@pytest.mark.asyncio
async def test_missing_vr_scope_disables_only_teacher_speech(session, monkeypatch):
    unity = participant("vr_509521")
    teacher = participant("teacher-1", metadata=scoped_metadata("teacher"))
    room = Room(unity, teacher)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)
    process_packet = AsyncMock()
    monkeypatch.setattr(agent_v2, "_process_data_packet", process_packet)
    session.say = AsyncMock()

    await agent_v2.entrypoint(ctx)
    for sender, topic, payload in (
        (teacher, "", b'{"event":"SPEAK_SCRIPT","text":"Hello"}'),
        (unity, agent_v2.VOICE_TOPIC, b'{"event":"SET_ACTIVE_QUEST"}'),
    ):
        room.emit(
            "data_received",
            SimpleNamespace(participant=sender, topic=topic, data=payload),
        )
    await asyncio.gather(*tuple(runtime.background_tasks))

    session.say.assert_not_awaited()
    process_packet.assert_awaited_once_with(
        ANY,
        session,
        runtime,
        agent_v2.VOICE_TOPIC,
        b'{"event":"SET_ACTIVE_QUEST"}',
    )


@pytest.mark.asyncio
async def test_replaced_teacher_sid_cannot_use_a_queued_speech_packet(
    session, monkeypatch
):
    unity = participant("vr_509521", metadata=scoped_metadata("vr"), sid="vr-sid")
    teacher = participant(
        "teacher-1", metadata=scoped_metadata("teacher"), sid="teacher-old"
    )
    room = Room(unity, teacher)
    ctx = context(room)
    runtime = agent_v2.JobRuntime(ctx)
    monkeypatch.setattr(agent_v2, "JobRuntime", lambda _: runtime)
    session.say = AsyncMock()
    start_gate = asyncio.Event()
    startup_started = asyncio.Event()

    async def delayed_start(**_kwargs):
        startup_started.set()
        await start_gate.wait()

    session.start.side_effect = delayed_start
    task = asyncio.create_task(agent_v2.entrypoint(ctx))
    try:
        await startup_started.wait()
        room.emit(
            "data_received",
            SimpleNamespace(
                participant=teacher,
                topic="",
                data=b'{"event":"SPEAK_SCRIPT","text":"Hello"}',
            ),
        )
        room.remote_participants[teacher.identity] = participant(
            teacher.identity,
            metadata=scoped_metadata("teacher"),
            sid="teacher-new",
        )
        start_gate.set()
        await task
        await asyncio.gather(*tuple(runtime.background_tasks))
    finally:
        start_gate.set()
        if not task.done():
            task.cancel()
            await asyncio.gather(task, return_exceptions=True)

    session.say.assert_not_awaited()


def test_should_agent_subscribe_publication_allows_only_microphone_and_rejects_vr_game_audio():
    mic_pub = SimpleNamespace(
        name="microphone",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_MICROPHONE,
    )
    game_audio_unknown = SimpleNamespace(
        name="vr_game_audio",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_UNKNOWN,
    )
    game_audio_spoofed_mic = SimpleNamespace(
        name="vr_game_audio",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_MICROPHONE,
    )
    other_unknown_audio = SimpleNamespace(
        name="ambient_bgm",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_UNKNOWN,
    )
    pov_video = SimpleNamespace(
        name="pov_camera",
        kind=rtc.TrackKind.KIND_VIDEO,
        source=rtc.TrackSource.SOURCE_CAMERA,
    )

    assert agent_v2.should_agent_subscribe_publication(mic_pub) is True
    assert agent_v2.should_agent_subscribe_publication(game_audio_unknown) is False
    assert agent_v2.should_agent_subscribe_publication(game_audio_spoofed_mic) is False
    assert agent_v2.should_agent_subscribe_publication(other_unknown_audio) is False
    assert agent_v2.should_agent_subscribe_publication(pov_video) is False


@pytest.mark.asyncio
async def test_entrypoint_subscribes_only_microphone_and_ignores_vr_game_audio(session):
    vr = participant("vr_509521")
    room = Room(vr)
    ctx = context(room)

    await agent_v2.entrypoint(ctx)

    ctx.connect.assert_awaited_once_with(auto_subscribe=agent_v2.AutoSubscribe.SUBSCRIBE_NONE)

    mic_pub = SimpleNamespace(
        name="microphone",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_MICROPHONE,
        set_subscribed=MagicMock(),
    )
    game_audio_pub = SimpleNamespace(
        name="vr_game_audio",
        kind=rtc.TrackKind.KIND_AUDIO,
        source=rtc.TrackSource.SOURCE_UNKNOWN,
        set_subscribed=MagicMock(),
    )
    pov_pub = SimpleNamespace(
        name="pov_camera",
        kind=rtc.TrackKind.KIND_VIDEO,
        source=rtc.TrackSource.SOURCE_CAMERA,
        set_subscribed=MagicMock(),
    )

    room.emit("track_published", mic_pub, vr)
    room.emit("track_published", game_audio_pub, vr)
    room.emit("track_published", pov_pub, vr)

    mic_pub.set_subscribed.assert_called_once_with(True)
    game_audio_pub.set_subscribed.assert_not_called()
    pov_pub.set_subscribed.assert_not_called()
