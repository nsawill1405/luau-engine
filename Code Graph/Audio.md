---
title: Audio
type: code-node
project: Luau Engine
tags:
  - code-graph
  - luau-engine
---

# Audio

`LuauEngine.Audio` plays mono and stereo clips through OpenAL Soft. It uses Silk.NET.OpenAL 2.23.0 and Silk.NET.OpenAL.Soft.Native 1.23.1. Silk and OpenAL types stay inside the project.

`AudioClipData` stays in `LuauEngine.Assets` because the WAV importer owns it. `LuauEngine.Audio` references `LuauEngine.Assets`, and `LuauEngine.Assets` does not reference back, so the dependency direction is `Audio -> Assets -> Scene`. `AssetClipResolver.Create(database)` turns an asset database into the `Func<string, AudioClipData>` that `AudioSystem.Update` and `Play` use.

## Device and silent output

`AudioSettings` chooses `AudioOutput.Default` or `AudioOutput.Silent`. Silent output sets `ALSOFT_DRIVERS=null` in the native process environment before Silk loads OpenAL Soft, then opens the explicit `No Output` device. `OpenAlSoftLibrary.ResolvePath` finds the packaged native library under the output's `runtimes` folder, and `OpenAlSoftNativeContext` loads that absolute path with `NativeLibrary.Load`. This avoids Silk's library-name search and never falls back to a system OpenAL. .NET's managed `Environment.SetEnvironmentVariable` does not reliably reach native `getenv`, so `NativeEnvironment` calls the platform C runtime instead (`libc.so.6` on Linux, `libc` on macOS, and `ucrtbase` on Windows). Opening `No Output` is deliberate. If backend selection fails, device creation fails rather than falling back to the speakers. The null backend still advances source state in real time, but it renders no samples to hardware. Tests and `validate-stack.sh` use only this mode.

`OpenAlAudioDevice` implements the internal `IAudioDevice` abstraction. It creates PCM16 buffers and voices, sets voice position, gain, pitch, looping, inverse clamped distance parameters, and the listener pose. The distance model is OpenAL's inverse distance clamped model.

OpenAL context switching is thread-local and the backends do not all tolerate concurrent cross-device calls, so `OpenAlAudioDevice` runs every native call under one process-wide lock and puts its own context back first. Audio calls are cheap and infrequent, so the serialization never shows up, and parallel tests can open several silent devices at once.

The engine world is left-handed: positive Y is up, positive Z is forward, and positive X is right. OpenAL is right-handed, with its identity listener looking down negative Z. `OpenAlSpace` is the single conversion point between those conventions. `OpenAlAudioDevice` mirrors Z for positions and listener forward/up vectors before passing them to OpenAL, so a world-space source at positive X remains on OpenAL's right and a source at positive Z remains in front.

## Voices

`AudioSystem` creates a pool of `MaxVoices` device voices. `SoundHandle` contains the slot id and a generation, so a handle stored before a voice is stolen cannot control the new sound in that slot.

When the pool is full, the system steals the lowest-priority voice. Equal priority steals the oldest sound. A lower-priority new sound is rejected and returns `SoundHandle.None`. `Update` reclaims voices whose sources have finished.

Clips are converted from float samples to PCM16 and cached by clip object reference. Spatial playback always uses a mono buffer because OpenAL does not spatialise stereo sources. Stereo clips are downmixed by averaging left and right. Non-spatial stereo playback keeps both channels.

## ECS update

`Update(EcsWorld, resolveClip)` reads one listener and the audio sources. The listener is the entity with `AudioListenerComponent` and `TransformComponent`; without one, the listener sits at the origin. Rotation uses the scene convention Z, then X, then Y. Positive Z is forward and positive Y is up.

A `PlayOnStart` source starts once during its entity's lifetime. Spatial voices follow their entity transform on every update, while volume, pitch, loop, and distance changes are pushed to the voice. Destroyed entities stop their voices. `Play(entity)` and `Stop(entity)` use the resolver stored by the most recent `Update`.

`MasterVolume` multiplies every voice gain. `PlayOneShot` plays a sound outside the ECS source lifetime and returns a handle for `IsPlaying`, `Stop`, `SetVolume`, and `SetPitch`.

## Links

- Reads audio components and transforms from the [[Scene ECS Model]].
- Loads clip data produced by the [[Asset Pipeline]].
- Has its silent OpenAL check in [[Architecture Validation]].
