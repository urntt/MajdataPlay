using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using MajdataPlay.Import;
using MajdataPlay.Tests.Game.Misc.Support;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

#nullable enable
namespace MajdataPlay.Tests.Game.Misc.Import
{
    /// <summary>
    /// Covers the bundled Universal Rhythm Chart converters run by <see cref="UrcConverter"/>: a small simai chart is converted
    /// to the files of a Phira .pez package and back. The exact output is checked against the URC command line when the bundle
    /// is rebuilt (Tools/Urc/README.md); these tests check that the bundle loads in the engine and keeps the notes.
    /// </summary>
    public class UrcConverterTests
    {
        /// <summary>The files next to the fixture chart, from which the music and the cover are chosen.</summary>
        private static readonly string[] ChartFiles = { "maidata.txt", "track.mp3", "bg.png" };

        /// <summary>The largest numerator or denominator of an RPE beat that Phira reads (an unsigned 32-bit integer).</summary>
        private const long MaxBeatFraction = 4294967295L;

        /// <summary>Checks that the Master chart of the fixture becomes a .pez chart with its four notes and its metadata.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator SimaiToPez_ConvertsChartAndMetadata()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var result = await UrcConverter.SimaiToPezAsync(ChartFixture.CreateMaidata("Song"), 5, ChartFiles);
                await UniTask.SwitchToMainThread();

                Assert.That(result.Inote, Is.EqualTo(5));
                Assert.That(result.Music, Is.EqualTo("track.mp3"));
                Assert.That(result.Illustration, Is.EqualTo("bg.png"));
                Assert.That(result.InfoYaml, Does.Contain("name: \"Song\""));
                Assert.That(result.InfoYaml, Does.Contain("chart: \"chart.json\""));
                Assert.That(result.InfoYaml, Does.Contain("music: \"track.mp3\""));
                var chart = JObject.Parse(result.ChartJson);
                var lines = (JArray)chart["judgeLineList"]!;
                var noteCount = 0;
                foreach (var line in lines)
                {
                    noteCount += (line["notes"] as JArray)?.Count ?? 0;
                }
                Assert.That(noteCount, Is.EqualTo(4));
                Assert.That(result.Report, Is.Not.Empty);
            });
        }

        /// <summary>
        /// Checks that a hold timed in seconds across a run of decimal tempo changes, as charts converted from the arcade have,
        /// becomes a chart Phira can import: every beat fraction fits an unsigned 32-bit integer, and the rounding is reported.
        /// Written exactly, the end of the hold needs a far larger denominator, which made Phira refuse the whole chart.
        /// </summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator SimaiToPez_KeepsBeatsWithinPhiraLimits()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var maidata = "&inote_5=\n(88.8){4}4h[#3.2861],(78.8),(68.8),(58.8),(48.8),(38.8),(88.8),5,,,\nE";

                var result = await UrcConverter.SimaiToPezAsync(maidata, 5, ChartFiles);
                await UniTask.SwitchToMainThread();

                var beats = new List<JArray>();
                CollectBeats(JToken.Parse(result.ChartJson), beats);
                Assert.That(beats, Is.Not.Empty);
                foreach (var beat in beats)
                {
                    var text = beat.ToString(Formatting.None);
                    Assert.That((long)beat[1], Is.LessThanOrEqualTo(MaxBeatFraction), text);
                    Assert.That((long)beat[2], Is.LessThanOrEqualTo(MaxBeatFraction), text);
                }
                Assert.That(result.Report.Any(line => line.Contains("rpe.beat-rounded")), Is.True);
            });
        }

        /// <summary>Checks that a converted chart converts back to maidata.txt with the same notes, title and media.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator PezToSimai_RoundTripsNotes()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var pez = await UrcConverter.SimaiToPezAsync(ChartFixture.CreateMaidata("Song"), 5, ChartFiles);

                var simai = await UrcConverter.PezToSimaiAsync(pez.ChartJson, pez.InfoYaml, null);
                await UniTask.SwitchToMainThread();

                Assert.That(simai.Title, Is.EqualTo("Song"));
                Assert.That(simai.Music, Is.EqualTo("track.mp3"));
                Assert.That(simai.Illustration, Is.EqualTo("bg.png"));
                Assert.That(simai.Maidata, Does.Contain("&inote_5="));
                Assert.That(simai.Maidata, Does.Contain("(120){4}1,2,3,4,"));
            });
        }

        /// <summary>Checks that a PhiEdit (PEC) chart is read as PEC, with the title and media its info names.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator PezToSimai_ReadsPec()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var info = "name: \"PEC Song\"\nlevel: \"IN Lv.13\"\nmusic: \"song.ogg\"\nillustration: \"art.jpg\"\noffset: 0.1\n";

                var simai = await UrcConverter.PezToSimaiAsync(MediaFixture.PecChart, info, null);
                await UniTask.SwitchToMainThread();

                Assert.That(simai.Format, Is.EqualTo("pec"));
                Assert.That(simai.Title, Is.EqualTo("PEC Song"));
                Assert.That(simai.Music, Is.EqualTo("song.ogg"));
                Assert.That(simai.Illustration, Is.EqualTo("art.jpg"));
                Assert.That(simai.Maidata, Does.Contain("&inote_"));
            });
        }

        /// <summary>Checks that a chart URC cannot read fails with the reason URC gave.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator PezToSimai_InvalidChart_Throws()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var failure = default(Exception);

                try
                {
                    await UrcConverter.PezToSimaiAsync("{ \"not\": \"a chart\" }", null, null);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                await UniTask.SwitchToMainThread();

                Assert.That(failure, Is.InstanceOf<UrcConversionException>());
                Assert.That(failure!.Message, Is.Not.Empty);
            });
        }

        /// <summary>Collects every RPE beat, an array of three integers [whole, numerator, denominator], in a chart.</summary>
        /// <param name="token">The part of the chart to search.</param>
        /// <param name="beats">The list the beats are added to.</param>
        private static void CollectBeats(JToken token, List<JArray> beats)
        {
            if (token is JArray array && array.Count == 3 && array.All(item => item.Type == JTokenType.Integer))
            {
                beats.Add(array);
                return;
            }
            foreach (var child in token.Children())
            {
                CollectBeats(child is JProperty property ? property.Value : child, beats);
            }
        }
    }
}
