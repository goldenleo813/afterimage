using System;
using System.Collections.Generic;
using Afterimage.Light;
using UnityEngine;

namespace Afterimage
{
    public enum MatchState { Title, Countdown, Fighting, RoundOver, MatchOver }

    // Owns the match: the real simulation, the opponent's brain, the round flow, and, crucially,
    // the player's point of view. Views never touch true positions of anything but the player;
    // they ask this class what the player can see right now.
    [DefaultExecutionOrder(-50)]
    public class MatchDirector : MonoBehaviour
    {
        public PlayerInputBridge input;
        public int roundsToWin = 2;
        public float countdownSeconds = 1.8f;
        public float roundOverSeconds = 2.4f;

        public MatchState State { get; private set; } = MatchState.Title;
        public bool Paused { get; private set; }
        public DuelSim Sim { get; private set; }
        public DuelAI AI { get; private set; }
        public int Difficulty { get; private set; }
        public int Round { get; private set; }
        public int YourRounds { get; private set; }
        public int FoeRounds { get; private set; }
        public int LastRoundWinner { get; private set; } = -1;   // 0 you, 1 foe, -1 draw
        public float StateTime { get; private set; }

        // What you know of the opponent's health: it only changes when the light of the hit reaches you.
        public int KnownFoeHp { get; private set; }

        // Stats for the end screen.
        public int ShotsFired { get; private set; }
        public int ShotsLanded { get; private set; }
        public float LongestDelayHit { get; private set; }

        // The moment being rendered: one tick behind the simulation, interpolated, so motion is smooth.
        public double ViewTime { get; private set; }

        public event Action<MatchState> StateChanged;
        public event Action<LightEvent, double> EventSeen;        // event, delay with which you saw it
        public event Action<bool> PauseChanged;

        float accumulator;
        readonly HashSet<int> delivered = new HashSet<int>();
        readonly Dictionary<Bullet, float> fireDelay = new Dictionary<Bullet, float>();

        public Duelist You => Sim.Duelists[0];
        public Duelist Foe => Sim.Duelists[1];

        void Awake()
        {
            NewSim(0);
        }

        // ---- flow -------------------------------------------------------------------------------

        public void StartMatch(int difficulty)
        {
            Difficulty = Mathf.Clamp(difficulty, 0, 2);
            YourRounds = FoeRounds = 0;
            Round = 0;
            ShotsFired = ShotsLanded = 0;
            LongestDelayHit = 0f;
            SetPaused(false);
            NextRound();
        }

        public void Rematch() => StartMatch(Difficulty);

        public void BackToTitle()
        {
            SetPaused(false);
            NewSim(0);
            SetState(MatchState.Title);
        }

        public void TogglePause()
        {
            if (State == MatchState.Countdown || State == MatchState.Fighting || State == MatchState.RoundOver) SetPaused(!Paused);
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        void NextRound()
        {
            Round++;
            NewSim(Round);
            SetState(MatchState.Countdown);
        }

        void NewSim(int round)
        {
            Sim = new DuelSim();
            AI = new DuelAI(1, AIProfile.ForLevel(Difficulty), 9001 + round * 31 + Difficulty * 7);
            Sim.OnHit = OnTrueHit;
            KnownFoeHp = Duelist.MaxHp;
            delivered.Clear();
            fireDelay.Clear();
            accumulator = 0f;
            ViewTime = 0.0;
        }

        void SetState(MatchState s)
        {
            State = s;
            StateTime = 0f;
            Sim.InputsEnabled = s == MatchState.Fighting;
            StateChanged?.Invoke(s);
        }

        // ---- loop -------------------------------------------------------------------------------

        void Update()
        {
            if (Paused) return;
            float dt = Time.deltaTime;
            StateTime += dt;

            switch (State)
            {
                case MatchState.Countdown:
                    if (StateTime >= countdownSeconds) SetState(MatchState.Fighting);
                    break;
                case MatchState.Fighting:
                    Simulate(dt);
                    ResolveRound();
                    break;
                case MatchState.RoundOver:
                    Simulate(dt);                          // let bullets and light finish travelling
                    if (StateTime >= roundOverSeconds)
                    {
                        if (YourRounds >= roundsToWin || FoeRounds >= roundsToWin) SetState(MatchState.MatchOver);
                        else NextRound();
                    }
                    break;
                case MatchState.Title:
                case MatchState.MatchOver:
                    Simulate(dt, idle: true);              // the arena keeps breathing behind menus
                    break;
            }
        }

        void Simulate(float dt, bool idle = false)
        {
            accumulator += Mathf.Min(dt, 0.1f);
            while (accumulator >= Arena.Dt)
            {
                accumulator -= Arena.Dt;
                var yours = idle ? default : input.ReadTick(You.Position);
                var theirs = idle ? default : AI.Think(Sim);
                Sim.Step(yours, theirs);
                TrackNewBullets();
            }
            ViewTime = Math.Max(0.0, Sim.Time - Arena.Dt + accumulator);
            DeliverEvents();
        }

        void TrackNewBullets()
        {
            // The sim prunes old bullets, so track new ones by identity rather than by index.
            foreach (var b in Sim.Bullets)
            {
                if (b.Owner != 0 || fireDelay.ContainsKey(b)) continue;
                ShotsFired++;
                var s = SeeFoe();
                fireDelay[b] = s.Visible ? (float)s.Delay : 0f;   // how old the image you aimed at was
            }
        }

        void OnTrueHit(Duelist target, Bullet b)
        {
            if (target.Index != 1) return;
            ShotsLanded++;
            if (fireDelay.TryGetValue(b, out var d)) LongestDelayHit = Mathf.Max(LongestDelayHit, d);
        }

        // Light reaching the player turns true events into things that happened, as far as they know.
        void DeliverEvents()
        {
            var eye = YourViewPosition;
            foreach (var e in Sim.Events)
            {
                if (delivered.Contains(e.Id)) continue;
                if (!LightCone.HasArrived(e.Position, e.Time, eye, ViewTime, Arena.C)) continue;
                delivered.Add(e.Id);
                if (e.Kind == LightEventKind.Hit && e.Owner == 1) KnownFoeHp = Mathf.Max(0, KnownFoeHp - 1);
                EventSeen?.Invoke(e, ViewTime - e.Time);
            }
        }

        void ResolveRound()
        {
            bool youDown = !You.Alive;
            // You only win the round once you have *seen* the opponent fall.
            bool foeDownSeen = !Foe.Alive && KnownFoeHp <= 0;
            if (!youDown && !foeDownSeen) return;

            if (youDown && !Foe.Alive) LastRoundWinner = -1;          // both fell: replay the round
            else if (youDown) { LastRoundWinner = 1; FoeRounds++; }
            else { LastRoundWinner = 0; YourRounds++; }
            SetState(MatchState.RoundOver);
        }

        // ---- the player's point of view --------------------------------------------------------

        public Vector2 YourViewPosition => You.Path.PositionAt(ViewTime);

        public Sighting SeeFoe() => LightCone.See(Foe.Worldline, YourViewPosition, ViewTime, Arena.C);

        public Sighting SeeFoeAt(double viewTime) =>
            LightCone.See(Foe.Worldline, You.Path.PositionAt(viewTime), viewTime, Arena.C);

        public Sighting SeeBullet(Bullet b) => LightCone.See(b.Worldline, YourViewPosition, ViewTime, Arena.C);

        public bool YouWonMatch => YourRounds >= roundsToWin;
    }
}
