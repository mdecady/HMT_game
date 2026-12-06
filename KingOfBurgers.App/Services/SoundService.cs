using System.Collections.Concurrent;
using System.IO;
using System.Media;

namespace KingOfBurgers.App.Services;

public sealed class SoundService : ISoundService
{
	private const int SampleRate = 44100;
	private const short Channels = 1;
	private const short BitsPerSample = 16;

	private readonly string _soundsDirectory;
	private readonly ConcurrentDictionary<SoundEffect, byte[]> _generatedCache = new();
	private volatile bool _isMuted;

	public bool IsMuted
	{
		get => _isMuted;
		set => _isMuted = value;
	}

	public SoundService(string? soundsDirectory = null)
	{
		_soundsDirectory = soundsDirectory
			?? Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");
	}

	public Task PlayAsync(SoundEffect effect, CancellationToken cancellationToken = default)
	{
		if (IsMuted || cancellationToken.IsCancellationRequested)
		{
			return Task.CompletedTask;
		}

		return Task.Run(() => PlayInternal(effect, cancellationToken), cancellationToken);
	}

	private void PlayInternal(SoundEffect effect, CancellationToken cancellationToken)
	{
		if (IsMuted || cancellationToken.IsCancellationRequested)
		{
			return;
		}

		try
		{
			var wavPath = Path.Combine(_soundsDirectory, $"{effect}.wav");
			if (File.Exists(wavPath))
			{
				using var filePlayer = new SoundPlayer(wavPath);
				filePlayer.PlaySync();
				return;
			}

			var wavBytes = _generatedCache.GetOrAdd(effect, BuildWavBytes);
			using var stream = new MemoryStream(wavBytes, writable: false);
			using var player = new SoundPlayer(stream);
			player.PlaySync();
		}
		catch
		{
			// Ошибка аудиоустройства или повреждённый файл не должны ронять игру
		}
	}

	private static byte[] BuildWavBytes(SoundEffect effect)
	{
		var tones = GetPattern(effect);

		var totalSamples = 0;
		foreach (var tone in tones)
		{
			totalSamples += SampleRate * tone.DurationMs / 1000;
		}

		const short blockAlign = Channels * (BitsPerSample / 8);
		const int byteRate = SampleRate * blockAlign;
		var dataSize = totalSamples * blockAlign;

		using var ms = new MemoryStream(44 + dataSize);
		using (var writer = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
		{
			// 44-байтный RIFF/WAVE PCM-заголовок
			writer.Write("RIFF"u8);
			writer.Write(36 + dataSize);
			writer.Write("WAVE"u8);

			writer.Write("fmt "u8);
			writer.Write(16);               // Размер блока fmt для PCM
			writer.Write((short)1);         // Формат 1 = PCM без сжатия
			writer.Write(Channels);
			writer.Write(SampleRate);
			writer.Write(byteRate);
			writer.Write(blockAlign);
			writer.Write(BitsPerSample);

			writer.Write("data"u8);
			writer.Write(dataSize);

			foreach (var tone in tones)
			{
				WriteToneSamples(writer, tone);
			}
		}

		return ms.ToArray();
	}

	private static void WriteToneSamples(BinaryWriter writer, Tone tone)
	{
		var sampleCount = SampleRate * tone.DurationMs / 1000;
		if (sampleCount <= 0)
		{
			return;
		}

		if (tone.StartHz <= 0)
		{
			for (var i = 0 ; i < sampleCount ; i++)
			{
				writer.Write((short)0);
			}
			return;
		}

		var fadeInSamples = Math.Min(SampleRate * 6 / 1000, sampleCount / 4);
		var fadeOutSamples = Math.Min(SampleRate * 18 / 1000, sampleCount / 2);

		var phase1 = 0.0;
		var phase2 = 0.0;
		var twoPiOverRate = 2.0 * Math.PI / SampleRate;

		for (var i = 0 ; i < sampleCount ; i++)
		{
			var progress = sampleCount > 1 ? (double)i / (sampleCount - 1) : 0.0;
			var currentHz = tone.StartHz + (tone.EndHz - tone.StartHz) * progress;

			phase1 += twoPiOverRate * currentHz;
			var sample = Math.Sin(phase1);

			if (tone.SecondHz is double secondHz && secondHz > 0)
			{
				phase2 += twoPiOverRate * secondHz;
				sample = 0.6 * sample + 0.4 * Math.Sin(phase2);
			}

			var envelope = 1.0;
			if (fadeInSamples > 0 && i < fadeInSamples)
			{
				envelope *= (double)i / fadeInSamples;
			}
			if (fadeOutSamples > 0 && i >= sampleCount - fadeOutSamples)
			{
				envelope *= (double)(sampleCount - 1 - i) / fadeOutSamples;
			}

			var scaled = Math.Clamp(sample * tone.Volume * envelope, -1.0, 1.0);
			writer.Write((short)(scaled * short.MaxValue));
		}
	}

	private static Tone[] GetPattern(SoundEffect effect) => effect switch
	{
		// Короткий мягкий спад при сбросе
		SoundEffect.Drop =>
		[
			new Tone(520, 260, 70, 0.25)
		],
		// Приятный восходящий двойной сигнал с созвучием
		SoundEffect.Perfect =>
		[
			new Tone(587.33, 587.33, 75, 0.28),
			new Tone(880.00, 880.00, 150, 0.30, SecondHz: 1108.73)
		],
		// Тёплый двухнотный подъём
		SoundEffect.Good =>
		[
			new Tone(523.25, 523.25, 65, 0.25),
			new Tone(659.25, 659.25, 95, 0.26)
		],
		// Короткий приглушённый шаг вниз
		SoundEffect.Poor =>
		[
			new Tone(392.00, 349.23, 110, 0.24)
		],
		// Низкий спадающий тон промаха
		SoundEffect.Miss =>
		[
			new Tone(280, 120, 240, 0.30)
		],
		// Короткий двойной низкий сигнал ошибки
		SoundEffect.InvalidAction =>
		[
			new Tone(165, 165, 55, 0.30, SecondHz: 247.5),
			new Tone(0, 0, 25, 0.0),
			new Tone(140, 140, 70, 0.30, SecondHz: 210.0)
		],
		// Четырёхнотная фанфара победы
		SoundEffect.Win =>
		[
			new Tone(523.25, 523.25, 90, 0.28),
			new Tone(659.25, 659.25, 90, 0.28),
			new Tone(783.99, 783.99, 90, 0.28),
			new Tone(1046.50, 1046.50, 280, 0.32, SecondHz: 1318.51)
		],
		_ =>
		[
			new Tone(440, 440, 80, 0.25)
		]
	};

	private readonly record struct Tone(
		double StartHz,
		double EndHz,
		int DurationMs,
		double Volume = 0.28,
		double? SecondHz = null);
}