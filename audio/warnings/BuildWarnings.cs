// Renders the cockpit warnings of CockpitWarnings.cs as WAV. Run it through audio/build_warnings.sh.
// It speaks with the runtime voices of Lonapse and makes the tones itself. Piper varies a little on every run, so a
// new render never sounds exactly like the committed files.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Text;
using Lonapse;
static class BuildWarnings {
  const int R = 44100; static string repo, dir, run;
  class V { public string kind; public double pitch, tempo = 1, noise = -1, noiseW = -1; }
  static float[][] Speak(string tag, bool en, V v, string[] text) {
    RuntimeDelivery d = RuntimeDelivery.For(v.kind, en);
    double p = d.PitchSt + v.pitch, ls = Math.Max(1.0, Math.Pow(2, p / 12) / d.SpeedUp) / (d.Tempo * v.tempo);
    Func<double, string> F = x => x.ToString("0.0000", CultureInfo.InvariantCulture);
    var psi = new ProcessStartInfo(run + "/linux/piper") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
      Arguments = "--model \"" + repo + "/audio/build/runtime_voices/" + d.Voice + ".onnx\" --json-input --quiet --length_scale " + F(ls) + " --noise_scale " + F(v.noise < 0 ? d.NoiseScale : v.noise)
        + " --noise_w " + F(v.noiseW < 0 ? d.NoiseW : v.noiseW) + " --sentence_silence 0.12 --espeak_data \"" + run + "/espeak-ng-data\"" };
    psi.EnvironmentVariables["LD_LIBRARY_PATH"] = run + "/linux";
    var pr = Process.Start(psi); var so = pr.StandardOutput.ReadToEndAsync(); var se = pr.StandardError.ReadToEndAsync();
    var sb = new StringBuilder();
    for (int i = 0; i < text.Length; i++) {
      string say = en ? RuntimeSpeech.SpokenEnglish(text[i]) : RuntimeSpeech.Spoken(text[i]);
      
      sb.Append("{\"text\": " + RuntimeSpeech.Json(say) + (d.SpeakerId >= 0 ? ", \"speaker_id\": " + d.SpeakerId : "") + ", \"output_file\": " + RuntimeSpeech.Json(dir + "/raw_" + tag + i + ".wav") + "}\n");
    }
    byte[] b = new UTF8Encoding(false).GetBytes(sb.ToString()); pr.StandardInput.BaseStream.Write(b, 0, b.Length); pr.StandardInput.Close(); pr.WaitForExit();
    if (pr.ExitCode != 0) throw new Exception(tag + " piper " + pr.ExitCode + " " + se.Result);
    var r = new float[text.Length][];
    for (int i = 0; i < r.Length; i++) { r[i] = RuntimeSpeech.FromPiperWav(File.ReadAllBytes(dir + "/raw_" + tag + i + ".wav"), p, d.HighCutHz); if (r[i] == null) throw new Exception("silent " + tag + i); }
    return r;
  }
  static float[] Cat(params float[][] a) { int n = 0; foreach (var x in a) n += x.Length; var y = new float[n]; n = 0; foreach (var x in a) { x.CopyTo(y, n); n += x.Length; } return y; }
  static float[] Gap(double s) { return new float[(int)(s * R)]; }
  static float[] HighPass(float[] x, double hz) { var l = RuntimeSpeech.LowPass(x, R, hz); var y = new float[x.Length]; double a = Math.Exp(-2 * Math.PI * hz / R), p = 0, q = 0; for (int i = 0; i < x.Length; i++) { q = a * (q + x[i] - p); p = x[i]; y[i] = (float)q; } return y; }
  static float[] Level(float[] x, double db) { double g = Math.Pow(10, (db - RuntimeSpeech.GatedRmsDb(x)) / 20); var y = new float[x.Length]; for (int i = 0; i < x.Length; i++) y[i] = (float)(x[i] * g); return RuntimeSpeech.Limit(y, -1.5); }
  // the small speaker of a cockpit computer
  static float[] Panel(float[] x) {
    var y = HighPass(x, 260); int d = (int)(.0042 * R); var z = new float[y.Length];
    for (int i = 0; i < y.Length; i++) z[i] = y[i] + (i >= d ? .45f * z[i - d] : 0);
    return Level(RuntimeSpeech.LowPass(z, R, 5200), -16);
  }
  // a tone with strong overtones around edge
  static float[] Buzz(double f0, double f1, double sec, double db, double edge) {
    int n = (int)(sec * R); var y = new float[n]; double ph = 0;
    for (int i = 0; i < n; i++) { double t = i / (double)n, f = f0 + (f1 - f0) * t; ph += 2 * Math.PI * f / R; double w = 0;
      for (int h = 1; h * f < edge * 3.5; h++) { double z = (h * f - edge) / (edge * .3); w += ((h == 1 ? 1 : .12) + .75 * Math.Exp(-z * z)) * Math.Sin(h * ph + h); }
      y[i] = (float)(w * Math.Min(1, Math.Min(i, n - i) / (.005 * R))); }
    return Level(y, db);
  }
  static readonly double[][] Over = { new double[]{-16,-5,-15,-18,-22,-19,-18}, new double[]{-15,-1,-23,-17,-20,-22,-29}, new double[]{-12,0,-13,-17,-14,-31,-26},
                                      new double[]{-11,-11,-17,-17,-30,-31,-33}, new double[]{-7,-13,-16,-21,-26,-28,-34}, new double[]{-10,-15,-19,-34,-28,-34,-38} };
  static readonly double[] Loud = { .17, .26, .27, .27, .33, .53 };
  // 400 to 800 Hz in 0.3 s. The overtones and loudness follow a measurement of a real warning tone, no recording is used.
  static float[] Whoop() {
    int n = (int)(.3 * R); var y = new float[n]; double ph = 0;
    for (int i = 0; i < n; i++) { double t = i / (double)n, u = Math.Max(0, Math.Min(4.999, t * 6 - .4)); int k = (int)u; double f = u - k; ph += 2 * Math.PI * (400 + 400 * t) / R;
      double w = Math.Sin(ph); for (int h = 0; h < 7; h++) w += Math.Pow(10, (Over[k][h] * (1 - f) + Over[k + 1][h] * f) / 20) * Math.Sin((h + 2) * ph + h);
      y[i] = (float)(w * (Loud[k] * (1 - f) + Loud[k + 1] * f) * Math.Min(1, Math.Min(i, n - i) / (.004 * R))); }
    return Level(y, -15);
  }
  static void Save(string name, float[] x) {
    using (var w = new BinaryWriter(File.Create(dir + "/" + name + ".wav"))) { int n = x.Length * 2;
      w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(R); w.Write(R * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n);
      foreach (float v in x) w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32767)); }
    Console.WriteLine(name + "  " + (x.Length / (double)R).ToString("0.00") + " s");
  }
  static void Main(string[] a) {
    repo = a[0]; dir = a[1]; run = repo + "/audio/build/runtime/Runtime";
    string[] names = { "pull_up", "wheels", "sinking", "bank_angle", "traffic", "stall", "terrain", "height_500", "height_100", "height_50", "height_40", "height_30", "height_20", "height_10" };
    var text = new[] {
      new[] { "¡Sube, sube!", "¿Ruedas?", "Caes, caes.", "De lado, de lado.", "¡Nave, nave!", "¡Baja el morro!", "¡Tierra, tierra!", "Quinientos.", "Cien.", "Cincuenta.", "Cuarenta.", "Treinta.", "Veinte.", "Diez." },
      new[] { "Pull up! Pull up!", "Too low. Wheels?", "Sinking. Sinking.", "Bank angle. Bank angle.", "Traffic! Traffic!", "Stall! Nose down!", "Terrain! Terrain!", "Five hundred.", "One hundred.", "Fifty.", "Forty.", "Thirty.", "Twenty.", "Ten." } };
    float[] buzz = Buzz(300, 300, .11, -18, 950), two = Cat(buzz, Gap(.05), buzz, Gap(.06)), fall = Cat(Buzz(480, 270, .28, -17, 950), Gap(.06));
    float[] q = Buzz(360, 360, .08, -17, 950), four = Cat(q, Gap(.04), q, Gap(.04), q, Gap(.04), q, Gap(.06)), whoop = Cat(Whoop(), Whoop(), Gap(.06)), none = new float[0];
    float[][] before = { whoop, two, fall, two, none, four, two, none, none, none, none, none, none, none };
    for (int l = 0; l < 2; l++) {
      bool en = l == 1;
      // the crew man, far lower and flatter than he speaks on the radio
      var v = new V { kind = "m", pitch = en ? -6.5 : -4.5, tempo = en ? 1.15 : 1.25, noise = .35, noiseW = .35 };
      float[][] w = Speak("w" + l + "_", en, v, text[l]);
      for (int i = 0; i < w.Length; i++) Save(names[i] + (en ? "_en" : "_lo"), Cat(before[i], Panel(w[i])));
    }
  }
}
