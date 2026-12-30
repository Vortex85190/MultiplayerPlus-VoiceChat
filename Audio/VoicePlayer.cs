using System;
using UnityEngine;

namespace MultiplayerPlusVoiceChat.Audio
{
    internal sealed class VoicePlayer : MonoBehaviour
    {
        private const int RingBufferCapacity = 16000;
        private const int JitterBufferSamples = 640;

        private readonly object _lock = new();
        private readonly float[] _ringBuffer = new float[RingBufferCapacity];
        private int _writePos;
        private int _readPos;
        private int _available;
        private bool _buffering = true;

        private float _resamplePhase;
        private float _lastSample;
        private int _inputSampleRate = 16000;
        private int _outputSampleRate = 48000;
        private float _lastPacketTime = -10f;
        private bool _muted;

        private AudioSource _audioSource = null!;
        private AudioClip? _silentClip;

        public string UserId { get; private set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public float Volume { get; set; } = 1.0f;

        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                if (value)
                {
                    ClearBuffers();
                    _lastPacketTime = -10f;
                }
            }
        }

        public bool IsSpeaking => !_muted && (Time.realtimeSinceStartup - _lastPacketTime) < 0.35f;

        public void Setup(string userId, string userName)
        {
            UserId = userId;
            UserName = userName;
            _outputSampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            _lastPacketTime = -10f;

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 0f;
            _audioSource.bypassEffects = true;
            _audioSource.bypassListenerEffects = true;
            _audioSource.bypassReverbZones = true;
            _audioSource.priority = 0;
            _audioSource.volume = 1.0f;

            // Do NOT embed userId or userName inside Unity object names
            _silentClip = AudioClip.Create("MPPVC_Silent", _outputSampleRate, 1, _outputSampleRate, false);
            _audioSource.clip = _silentClip;
            _audioSource.loop = true;
            _audioSource.Play();
        }

        private void ClearBuffers()
        {
            lock (_lock)
            {
                Array.Clear(_ringBuffer, 0, _ringBuffer.Length);
                _writePos = 0;
                _readPos = 0;
                _available = 0;
                _buffering = true;
                _resamplePhase = 0f;
                _lastSample = 0f;
            }
        }

        private void OnDestroy()
        {
            ClearBuffers();
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.clip = null;
            }
            if (_silentClip != null)
            {
                Destroy(_silentClip);
                _silentClip = null;
            }
        }

        public void PushSamples(float[] samples, int count, int sampleRate)
        {
            if (_muted || samples == null || count <= 0 || count > samples.Length)
                return;
            if (sampleRate < 8000 || sampleRate > 48000)
                return;

            _inputSampleRate = sampleRate;
            _lastPacketTime = Time.realtimeSinceStartup;

            lock (_lock)
            {
                for (int i = 0; i < count; i++)
                {
                    if (_available >= RingBufferCapacity)
                    {
                        _readPos = (_readPos + 1) % RingBufferCapacity;
                        _available--;
                    }
                    _ringBuffer[_writePos] = samples[i];
                    _writePos = (_writePos + 1) % RingBufferCapacity;
                    _available++;
                }
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (data == null || channels <= 0)
                return;

            float vol = Volume;
            if (_muted || vol <= 0.001f)
            {
                lock (_lock)
                {
                    if (_available > 0 || _lastSample != 0f)
                    {
                        Array.Clear(_ringBuffer, 0, _ringBuffer.Length);
                        _available = 0;
                        _readPos = 0;
                        _writePos = 0;
                        _buffering = true;
                        _resamplePhase = 0f;
                        _lastSample = 0f;
                    }
                }
                Array.Clear(data, 0, data.Length);
                return;
            }

            float step = Mathf.Clamp((float)_inputSampleRate / _outputSampleRate, 0.05f, 6f);
            int frames = data.Length / channels;

            lock (_lock)
            {
                if (_buffering)
                {
                    if (_available < JitterBufferSamples)
                    {
                        Array.Clear(data, 0, data.Length);
                        return;
                    }
                    _buffering = false;
                }

                for (int f = 0; f < frames; f++)
                {
                    float sample = 0f;
                    if (_available > 0)
                    {
                        int nextIdx = (_readPos + 1) % RingBufferCapacity;
                        float s0 = _ringBuffer[_readPos];
                        float s1 = _available > 1 ? _ringBuffer[nextIdx] : s0;
                        sample = Mathf.Lerp(s0, s1, _resamplePhase) * vol;

                        _resamplePhase += step;
                        while (_resamplePhase >= 1f && _available > 0)
                        {
                            _resamplePhase -= 1f;
                            _lastSample = _ringBuffer[_readPos];
                            _readPos = (_readPos + 1) % RingBufferCapacity;
                            _available--;
                        }
                    }
                    else
                    {
                        _buffering = true;
                        _lastSample *= 0.9f;
                        sample = _lastSample * vol;
                    }

                    sample = Math.Clamp(sample, -1f, 1f);
                    for (int c = 0; c < channels; c++)
                        data[f * channels + c] = sample;
                }
            }
        }
    }
}
