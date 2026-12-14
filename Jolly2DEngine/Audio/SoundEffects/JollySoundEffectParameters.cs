using System.IO;

namespace Jolly2DEngine.Audio.SoundEffects
{
    public sealed class JollySoundEffectParameters
    {
        public int wave_type;
        public double sound_vol = 0.5;
        public bool filter_on;
        public double p_base_freq;
        public double p_freq_limit;
        public double p_freq_ramp;
        public double p_freq_dramp;
        public double p_duty;
        public double p_duty_ramp;
        public double p_vib_strength;
        public double p_vib_speed;
        public double p_vib_delay;
        public double p_env_attack;
        public double p_env_sustain;
        public double p_env_decay;
        public double p_env_punch;
        public double p_lpf_resonance;
        public double p_lpf_freq;
        public double p_lpf_ramp;
        public double p_hpf_freq;
        public double p_hpf_ramp;
        public double p_pha_offset;
        public double p_pha_ramp;
        public double p_repeat_speed;
        public double p_arp_speed;
        public double p_arp_mod;
        bool playing_sample = false;
        int phase;
        double fperiod;
        double fmaxperiod;
        double fslide;
        double fdslide;
        int period;
        double square_duty;
        double square_slide;
        int env_stage;
        int env_time;
        int[] env_length = new int[3];
        double env_vol;
        double fphase;
        double fdphase;
        int iphase;
        double[] phaser_buffer = new double[1024];
        int ipp;
        double[] noise_buffer = new double[32];
        double fltp;
        double fltdp;
        double fltw;
        double fltw_d;
        double fltdmp;
        double fltphp;
        double flthp;
        double flthp_d;
        double vib_phase;
        double vib_speed;
        double vib_amp;
        int rep_time;
        int rep_limit;
        int arp_time;
        int arp_limit;
        double arp_mod;

        double master_vol = 0.05;

        int rnd(int n) => Random.Shared.Next(n + 1);

        double frnd(double range) => rnd(10000) / 10000.0 * range;

        public JollySoundEffectParameters()
        {
            ResetParams();
        }

        public void ResetParams()
        {
            wave_type = 0;
            p_base_freq = 0.3;
            p_freq_limit = 0.0;
            p_freq_ramp = 0.0;
            p_freq_dramp = 0.0;
            p_duty = 0.0;
            p_duty_ramp = 0.0;
            p_vib_strength = 0.0;
            p_vib_speed = 0.0;
            p_vib_delay = 0.0;
            p_env_attack = 0.0;
            p_env_sustain = 0.3;
            p_env_decay = 0.4;
            p_env_punch = 0.0;
            filter_on = false;
            p_lpf_resonance = 0.0;
            p_lpf_freq = 1.0;
            p_lpf_ramp = 0.0;
            p_hpf_freq = 0.0;
            p_hpf_ramp = 0.0;
            p_pha_offset = 0.0;
            p_pha_ramp = 0.0;
            p_repeat_speed = 0.0;
            p_arp_speed = 0.0;
            p_arp_mod = 0.0;
        }

        void ResetSample(bool restart)
        {
            if (!restart)
                phase = 0;

            fperiod = 100.0 / (p_base_freq * p_base_freq + 0.001);
            period = (int)fperiod;
            fmaxperiod = 100.0 / (p_freq_limit * p_freq_limit + 0.001);
            fslide = 1.0 - System.Math.Pow((double)p_freq_ramp, 3.0) * 0.01;
            fdslide = -System.Math.Pow((double)p_freq_dramp, 3.0) * 0.000001;
            square_duty = 0.5 - p_duty * 0.5;
            square_slide = -p_duty_ramp * 0.00005;
            if (p_arp_mod >= 0.0)
                arp_mod = 1.0 - System.Math.Pow((double)p_arp_mod, 2.0) * 0.9;
            else
                arp_mod = 1.0 + System.Math.Pow((double)p_arp_mod, 2.0) * 10.0;

            arp_time = 0;
            arp_limit = (int)(System.Math.Pow(1.0 - p_arp_speed, 2.0) * 20000 + 32);
            if (p_arp_speed == 1.0)
                arp_limit = 0;

            if (!restart)
            {
                // reset filter
                fltp = 0.0;
                fltdp = 0.0;
                fltw = System.Math.Pow(p_lpf_freq, 3.0) * 0.1;
                fltw_d = 1.0 + p_lpf_ramp * 0.0001;
                fltdmp = 5.0 / (1.0 + System.Math.Pow(p_lpf_resonance, 2.0) * 20.0) * (0.01 + fltw);
                if (fltdmp > 0.8)
                    fltdmp = 0.8;

                fltphp = 0.0;
                flthp = System.Math.Pow(p_hpf_freq, 2.0) * 0.1;
                flthp_d = 1.0 + p_hpf_ramp * 0.0003;
                // reset vibrato
                vib_phase = 0.0;
                vib_speed = System.Math.Pow(p_vib_speed, 2.0) * 0.01;
                vib_amp = p_vib_strength * 0.5;
                // reset envelope
                env_vol = 0.0;
                env_stage = 0;
                env_time = 0;
                env_length[0] = (int)(p_env_attack * p_env_attack * 100000.0);
                env_length[1] = (int)(p_env_sustain * p_env_sustain * 100000.0);
                env_length[2] = (int)(p_env_decay * p_env_decay * 100000.0);
                fphase = System.Math.Pow(p_pha_offset, 2.0) * 1020.0;
                if (p_pha_offset < 0.0)
                    fphase = -fphase;

                fdphase = System.Math.Pow(p_pha_ramp, 2.0) * 1.0;
                if (p_pha_ramp < 0.0)
                    fdphase = -fdphase;

                iphase = System.Math.Abs((int)fphase);
                ipp = 0;
                for (int i = 0; i < 1024; i++)
                    phaser_buffer[i] = 0.0;

                for (int i = 0; i < 32; i++)
                    noise_buffer[i] = frnd(2.0) - 1.0;

                rep_time = 0;
                rep_limit = (int)(System.Math.Pow(1.0 - p_repeat_speed, 2.0) * 20000 + 32);
                if (p_repeat_speed == 0.0)
                    rep_limit = 0;
            }
        }

        void PlaySample()
        {
            ResetSample(false);
            playing_sample = true;
        }

        void SynthSample(int length, List<double> samples)
        {
            for (int i = 0; i < length; i++)
            {
                if (!playing_sample)
                    break;

                rep_time++;
                if (rep_limit != 0 && rep_time >= rep_limit)
                {
                    rep_time = 0;
                    ResetSample(true);
                }

                // frequency envelopes/arpeggios
                arp_time++;
                if (arp_limit != 0 && arp_time >= arp_limit)
                {
                    arp_limit = 0;
                    fperiod *= arp_mod;
                }

                fslide += fdslide;
                fperiod *= fslide;
                if (fperiod > fmaxperiod)
                {
                    fperiod = fmaxperiod;
                    if (p_freq_limit > 0.0)
                        playing_sample = false;
                }

                double rfperiod = fperiod;
                if (vib_amp > 0.0)
                {
                    vib_phase += vib_speed;
                    rfperiod = fperiod * (1.0 + System.Math.Sin(vib_phase) * vib_amp);
                }

                period = (int)rfperiod;
                if (period < 8)
                    period = 8;

                square_duty += square_slide;
                if (square_duty < 0.0)
                    square_duty = 0.0;

                if (square_duty > 0.5)
                    square_duty = 0.5;
                // volume envelope
                env_time++;
                if (env_time > env_length[env_stage])
                {
                    env_time = 0;
                    env_stage++;
                    if (env_stage == 3)
                    {
                        playing_sample = false;
                        break;
                    }
                }

                if (env_stage == 0)
                    env_vol = (double)env_time / env_length[0];

                if (env_stage == 1)
                    env_vol = 1.0 + System.Math.Pow(1.0 - (double)env_time / System.Math.Max(1, env_length[1]), 1.0) * 2.0 * p_env_punch;

                if (env_stage == 2)
                    env_vol = 1.0 - (double)env_time / System.Math.Max(1, env_length[2]);

                // phaser step
                fphase += fdphase;
                iphase = System.Math.Abs((int)fphase);
                if (iphase > 1023)
                    iphase = 1023;

                if (flthp_d != 0.0)
                {
                    flthp *= flthp_d;
                    if (flthp < 0.00001)
                        flthp = 0.00001;

                    if (flthp > 0.1)
                        flthp = 0.1;
                }

                double ssample = 0.0;
                for (int si = 0; si < 8; si++) // 8x supersampling
                {
                    double sample = 0.0;
                    phase++;
                    if (phase >= period)
                    {
                        //              phase=0;
                        phase %= period;
                        if (wave_type == 3)
                            for (int n = 0; n < 32; n++)
                            {
                                noise_buffer[n] = frnd(2.0) - 1.0;
                            }
                    }
                    // base waveform
                    double fp = (double)phase / period;
                    switch (wave_type)
                    {
                        case 0: // square
                            if (fp < square_duty)
                                sample = 0.5;
                            else
                                sample = -0.5;
                            break;

                        case 1: // sawtooth
                            sample = 1.0 - fp * 2;
                            break;

                        case 2: // sine
                            sample = (double)System.Math.Sin(fp * 2 * System.Math.PI);
                            break;

                        case 3: // noise
                            sample = noise_buffer[phase * 32 / period];
                            break;
                    }

                    // lp filter
                    double pp = fltp;
                    fltw *= fltw_d;
                    if (fltw < 0.0)
                        fltw = 0.0;

                    if (fltw > 0.1)
                        fltw = 0.1;

                    if (p_lpf_freq != 1.0)
                    {
                        fltdp += (sample - fltp) * fltw;
                        fltdp -= fltdp * fltdmp;
                    }
                    else
                    {
                        fltp = sample;
                        fltdp = 0.0;
                    }

                    fltp += fltdp;
                    // hp filter
                    fltphp += fltp - pp;
                    fltphp -= fltphp * flthp;
                    sample = fltphp;
                    // phaser
                    phaser_buffer[ipp & 1023] = sample;
                    sample += phaser_buffer[(ipp - iphase + 1024) & 1023];
                    ipp = (ipp + 1) & 1023;
                    // final accumulation and envelope application
                    ssample += sample * env_vol;
                }

                ssample = ssample / 8 * master_vol;
                ssample *= 2.0 * sound_vol;
                samples.Add(double.IsFinite(ssample) ? System.Math.Clamp(ssample * 4, -1, 1) : 0);
            }
        }

        public void Preset(int i)
        {
            switch (i)
            {
                case 0: // pickup/coin
                    ResetParams();
                    p_base_freq = 0.4 + frnd(0.5);
                    p_env_attack = 0.0;
                    p_env_sustain = frnd(0.1);
                    p_env_decay = 0.1 + frnd(0.4);
                    p_env_punch = 0.3 + frnd(0.3);
                    if (rnd(1) != 0)
                    {
                        p_arp_speed = 0.5 + frnd(0.2);
                        p_arp_mod = 0.2 + frnd(0.4);
                    }

                    break;

                case 1: // laser/shoot
                    ResetParams();
                    wave_type = rnd(2);
                    if (wave_type == 2 && rnd(1) != 0)
                    {
                        wave_type = rnd(1);
                    }

                    p_base_freq = 0.5 + frnd(0.5);
                    p_freq_limit = p_base_freq - 0.2 - frnd(0.6);
                    if (p_freq_limit < 0.2)
                        p_freq_limit = 0.2;
                    p_freq_ramp = -0.15 - frnd(0.2);

                    if (rnd(2) == 0)
                    {
                        p_base_freq = 0.3 + frnd(0.6);
                        p_freq_limit = frnd(0.1);
                        p_freq_ramp = -0.35 - frnd(0.3);
                    }

                    if (rnd(1) != 0)
                    {
                        p_duty = frnd(0.5);
                        p_duty_ramp = frnd(0.2);
                    }
                    else
                    {
                        p_duty = 0.4 + frnd(0.5);
                        p_duty_ramp = -frnd(0.7);
                    }

                    p_env_attack = 0.0;
                    p_env_sustain = 0.1 + frnd(0.2);
                    p_env_decay = frnd(0.4);
                    if (rnd(1) != 0)
                        p_env_punch = frnd(0.3);
                    if (rnd(2) == 0)
                    {
                        p_pha_offset = frnd(0.2);
                        p_pha_ramp = -frnd(0.2);
                    }

                    if (rnd(1) != 0)
                        p_hpf_freq = frnd(0.3);

                    break;

                case 2: // explosion
                    ResetParams();
                    wave_type = 3;
                    if (rnd(1) != 0)
                    {
                        p_base_freq = 0.1 + frnd(0.4);
                        p_freq_ramp = -0.1 + frnd(0.4);
                    }
                    else
                    {
                        p_base_freq = 0.2 + frnd(0.7);
                        p_freq_ramp = -0.2 - frnd(0.2);
                    }

                    p_base_freq *= p_base_freq;
                    if (rnd(4) == 0)
                        p_freq_ramp = 0.0;

                    if (rnd(2) == 0)
                        p_repeat_speed = 0.3 + frnd(0.5);

                    p_env_attack = 0.0;
                    p_env_sustain = 0.1 + frnd(0.3);
                    p_env_decay = frnd(0.5);
                    if (rnd(1) == 0)
                    {
                        p_pha_offset = -0.3 + frnd(0.9);
                        p_pha_ramp = -frnd(0.3);
                    }

                    p_env_punch = 0.2 + frnd(0.6);
                    if (rnd(1) != 0)
                    {
                        p_vib_strength = frnd(0.7);
                        p_vib_speed = frnd(0.6);
                    }

                    if (rnd(2) == 0)
                    {
                        p_arp_speed = 0.6 + frnd(0.3);
                        p_arp_mod = 0.8 - frnd(1.6);
                    }

                    break;

                case 3: // powerup
                    ResetParams();
                    if (rnd(1) != 0)
                        wave_type = 1;
                    else
                        p_duty = frnd(0.6);

                    if (rnd(1) != 0)
                    {
                        p_base_freq = 0.2 + frnd(0.3);
                        p_freq_ramp = 0.1 + frnd(0.4);
                        p_repeat_speed = 0.4 + frnd(0.4);
                    }
                    else
                    {
                        p_base_freq = 0.2 + frnd(0.3);
                        p_freq_ramp = 0.05 + frnd(0.2);
                        if (rnd(1) != 0)
                        {
                            p_vib_strength = frnd(0.7);
                            p_vib_speed = frnd(0.6);
                        }
                    }

                    p_env_attack = 0.0;
                    p_env_sustain = frnd(0.4);
                    p_env_decay = 0.1 + frnd(0.4);
                    break;

                case 4: // hit/hurt
                    ResetParams();
                    wave_type = rnd(2);
                    if (wave_type == 2)
                        wave_type = 3;

                    if (wave_type == 0)
                        p_duty = frnd(0.6);

                    p_base_freq = 0.2 + frnd(0.6);
                    p_freq_ramp = -0.3 - frnd(0.4);
                    p_env_attack = 0.0;
                    p_env_sustain = frnd(0.1);
                    p_env_decay = 0.1 + frnd(0.2);
                    if (rnd(1) != 0)
                        p_hpf_freq = frnd(0.3);

                    break;

                case 5: // jump
                    ResetParams();
                    wave_type = 0;
                    p_duty = frnd(0.6);
                    p_base_freq = 0.3 + frnd(0.3);
                    p_freq_ramp = 0.1 + frnd(0.2);
                    p_env_attack = 0.0;
                    p_env_sustain = 0.1 + frnd(0.3);
                    p_env_decay = 0.1 + frnd(0.2);
                    if (rnd(1) != 0)
                        p_hpf_freq = frnd(0.3);

                    if (rnd(1) != 0)
                        p_lpf_freq = 1.0 - frnd(0.6);

                    break;

                case 6: // blip/select
                    ResetParams();
                    wave_type = rnd(1);
                    if (wave_type == 0)
                        p_duty = frnd(0.6);

                    p_base_freq = 0.2 + frnd(0.4);
                    p_env_attack = 0.0;
                    p_env_sustain = 0.1 + frnd(0.1);
                    p_env_decay = frnd(0.2);
                    p_hpf_freq = 0.1;
                    break;

                default:
                    break;
            }

        }

        public void Randomize()
        {
            p_base_freq = System.Math.Pow(frnd(2.0) - 1.0, 2.0);
            if (rnd(1) != 0)
                p_base_freq = System.Math.Pow(frnd(2.0) - 1.0, 3.0) + 0.5;

            p_freq_limit = 0.0;
            p_freq_ramp = System.Math.Pow(frnd(2.0) - 1.0, 5.0);
            if (p_base_freq > 0.7 && p_freq_ramp > 0.2)
                p_freq_ramp = -p_freq_ramp;

            if (p_base_freq < 0.2 && p_freq_ramp < -0.05)
                p_freq_ramp = -p_freq_ramp;

            p_freq_dramp = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_duty = frnd(2.0) - 1.0;
            p_duty_ramp = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_vib_strength = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_vib_speed = frnd(2.0) - 1.0;
            p_vib_delay = frnd(2.0) - 1.0;
            p_env_attack = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_env_sustain = System.Math.Pow(frnd(2.0) - 1.0, 2.0);
            p_env_decay = frnd(2.0) - 1.0;
            p_env_punch = System.Math.Pow(frnd(0.8), 2.0);
            if (p_env_attack + p_env_sustain + p_env_decay < 0.2)
            {
                p_env_sustain += 0.2 + frnd(0.3);
                p_env_decay += 0.2 + frnd(0.3);
            }

            p_lpf_resonance = frnd(2.0) - 1.0;
            p_lpf_freq = 1.0 - System.Math.Pow(frnd(1.0), 3.0);
            p_lpf_ramp = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            if (p_lpf_freq < 0.1 && p_lpf_ramp < -0.05)
                p_lpf_ramp = -p_lpf_ramp;

            p_hpf_freq = System.Math.Pow(frnd(1.0), 5.0);
            p_hpf_ramp = System.Math.Pow(frnd(2.0) - 1.0, 5.0);
            p_pha_offset = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_pha_ramp = System.Math.Pow(frnd(2.0) - 1.0, 3.0);
            p_repeat_speed = frnd(2.0) - 1.0;
            p_arp_speed = frnd(2.0) - 1.0;
            p_arp_mod = frnd(2.0) - 1.0;

        }

        public void Mutate()
        {
            if (rnd(1) != 0)
                p_base_freq += frnd(0.1) - 0.05;
            //      if(rnd(1) != 0) p_freq_limit+=frnd(0.1)-0.05;
            if (rnd(1) != 0)
                p_freq_ramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_freq_dramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_duty += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_duty_ramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_vib_strength += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_vib_speed += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_vib_delay += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_env_attack += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_env_sustain += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_env_decay += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_env_punch += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_lpf_resonance += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_lpf_freq += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_lpf_ramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_hpf_freq += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_hpf_ramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_pha_offset += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_pha_ramp += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_repeat_speed += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_arp_speed += frnd(0.1) - 0.05;

            if (rnd(1) != 0)
                p_arp_mod += frnd(0.1) - 0.05;

        }

        public void Load(string path)
        {
            using var r = new BinaryReader(File.OpenRead(path));
            int version = r.ReadInt32();
            if (version < 100 || version > 102)
                throw new InvalidDataException("Unsupported SFXR version.");

            ResetParams();
            wave_type = r.ReadInt32();
            if (wave_type < 0 || wave_type > 3)
                throw new InvalidDataException("Invalid waveform.");

            sound_vol = version == 102 ? r.ReadSingle() : 0.5;
            p_base_freq = r.ReadSingle();
            p_freq_limit = r.ReadSingle();
            p_freq_ramp = r.ReadSingle();
            if (version >= 101)
                p_freq_dramp = r.ReadSingle();

            p_duty = r.ReadSingle();
            p_duty_ramp = r.ReadSingle();
            p_vib_strength = r.ReadSingle();
            p_vib_speed = r.ReadSingle();
            p_vib_delay = r.ReadSingle();
            p_env_attack = r.ReadSingle();
            p_env_sustain = r.ReadSingle();
            p_env_decay = r.ReadSingle();
            p_env_punch = r.ReadSingle();
            filter_on = r.ReadBoolean();
            p_lpf_resonance = r.ReadSingle();
            p_lpf_freq = r.ReadSingle();
            p_lpf_ramp = r.ReadSingle();
            p_hpf_freq = r.ReadSingle();
            p_hpf_ramp = r.ReadSingle();
            p_pha_offset = r.ReadSingle();
            p_pha_ramp = r.ReadSingle();
            p_repeat_speed = r.ReadSingle();
            if (version >= 101)
                p_arp_speed = r.ReadSingle();

            if (version >= 101)
                p_arp_mod = r.ReadSingle();
        }

        public void Save(string path)
        {
            using var w = new BinaryWriter(File.Create(path));
            w.Write(102);
            w.Write(wave_type);
            w.Write((float)sound_vol);
            w.Write((float)p_base_freq);
            w.Write((float)p_freq_limit);
            w.Write((float)p_freq_ramp);
            w.Write((float)p_freq_dramp);
            w.Write((float)p_duty);
            w.Write((float)p_duty_ramp);
            w.Write((float)p_vib_strength);
            w.Write((float)p_vib_speed);
            w.Write((float)p_vib_delay);
            w.Write((float)p_env_attack);
            w.Write((float)p_env_sustain);
            w.Write((float)p_env_decay);
            w.Write((float)p_env_punch);
            w.Write(filter_on);
            w.Write((float)p_lpf_resonance);
            w.Write((float)p_lpf_freq);
            w.Write((float)p_lpf_ramp);
            w.Write((float)p_hpf_freq);
            w.Write((float)p_hpf_ramp);
            w.Write((float)p_pha_offset);
            w.Write((float)p_pha_ramp);
            w.Write((float)p_repeat_speed);
            w.Write((float)p_arp_speed);
            w.Write((float)p_arp_mod);
        }

        public double[] Render()
        {
            PlaySample();
            var samples = new List<double>();
            SynthSample(400000, samples);
            return samples.ToArray();
        }
    }
}
