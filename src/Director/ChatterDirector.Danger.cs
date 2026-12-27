namespace Lonapse
{
    // Real danger: no jokes, no small news, and the worst problem first. See DangerWatch.
    public partial class ChatterDirector
    {
        readonly DangerWatch danger = new DangerWatch();

        void DangerTick(float dt)
        {
            FlightSample s = host.sample;
            StressModel st = host.stress;
            bool was = danger.On;
            bool starts = danger.Update(new DangerInput
            {
                valid = s.valid && !s.eva && !s.packed && !AftermathOn, landed = s.landed, engineOut = s.engineOut, vs = s.vs,
                panic = KerbalVoice.AnyPanic(host.roster.voices), fuelFear = st.fuelFear,
                ground = st.comp[StressModel.Ground], spin = st.comp[StressModel.Spin], heat = st.comp[StressModel.Heat],
            }, dt);
            if (starts)
            {
                Log.Info("Danger: " + (danger.Cause ?? "panic") + ", no jokes and small news waits");
                if (HasChatItems()) DropChat("danger");
            }
            else if (was && !danger.On) Log.Info("Danger is over");
        }
    }
}
