using Celeste.Mod.Entities;
using Microsoft.Xna.Framework;
using Monocle;
using System;

namespace Celeste.Mod.VortexHelper.Entities;

[CustomEntity("VortexHelper/ChainPuffer")]
public class ChainPuffer : Puffer
{
	private const float ChainExplosionDelay = 0.1f;
    public float chainTimer = ChainExplosionDelay;
    public bool chainExplode = false;


	public ChainPuffer(EntityData data, Vector2 offset)
		: base(data, offset)
	{
	}

	public new void Explode()
	{
		chainExplode = false;
		Collider collider = base.Collider;
		base.Collider = pushRadius;
		Audio.Play("event:/new_content/game/10_farewell/puffer_splode", Position);
		sprite.Play("explode");

		DoEntityCustomInteraction();
		
		base.Collider = collider;
		Level level = SceneAs<Level>();
		level.Shake();
		level.Displacement.AddBurst(Position, 0.4f, 12f, 36f, 0.5f);
		level.Displacement.AddBurst(Position, 0.4f, 24f, 48f, 0.5f);
		level.Displacement.AddBurst(Position, 0.4f, 36f, 60f, 0.5f);
		for (float num = 0f; num < MathF.PI * 2f; num += 0.17453292f)
		{
			Vector2 position = base.Center + Calc.AngleToVector(num + Calc.Random.Range(-MathF.PI / 90f, MathF.PI / 90f), Calc.Random.Range(12, 18));
			level.Particles.Emit(Seeker.P_Regen, position, num);
		}
	}

	private void DoEntityCustomInteraction()
    {
        Player player = SceneAs<Level>().Tracker.GetEntity<Player>();

        // Touch Switches
        foreach (TouchSwitch e in this.Scene.Tracker.GetEntities<TouchSwitch>())
            if (CollideCheck(e))
                e.TurnOn();

        // Floating Debris
        foreach (FloatingDebris e in this.Scene.Tracker.GetEntities<FloatingDebris>())
            if (CollideCheck(e))
                e.OnExplode(this.Position);

        foreach (Actor e in CollideAll<Actor>())
        {
            switch (e)
            {
                case Player p:
                    p.ExplodeLaunch(this.Position, snapUp: false, sidesOnly: true);
                    break;

                case TheoCrystal crystal:
                    if (!this.Scene.CollideCheck<Solid>(this.Position, crystal.Center))
                        crystal.ExplodeLaunch(this.Position);
                    break;

                case ChainPuffer puffer:
					puffer.chainExplode = puffer.state != States.Gone;
                    break;

                case Puffer puffer:
                    VortexHelperModule.Puffer_Explode.Invoke(puffer, null);
                    VortexHelperModule.Puffer_GotoGone.Invoke(puffer, null);
                    break;

                case BowlPuffer puffer:
                    puffer.chainExplode = !puffer.exploded && puffer.state != BowlPuffer.States.Gone;
                    break;
            }
        }

        foreach (Solid e in CollideAll<Solid>())
        {
            switch (e)
            {
                case TempleCrackedBlock block:
                    block.Break(this.Position);
                    break;

                case ColorSwitch colorSwitch:
                    colorSwitch.Switch(Calc.FourWayNormal(e.Center - this.Center));
                    break;

                case DashBlock block:
                    block.Break(this.Center, Calc.FourWayNormal(e.Center - this.Center), true, true);
                    break;

                case FallingBlock block:
                    block.Triggered = true;
                    break;

                case MoveBlock block:
                    block.OnStaticMoverTrigger(null);
                    break;

                case CrushBlock block:
                    VortexHelperModule.CrushBlock_OnDashed.Invoke(block, new object[] { null, Calc.FourWayNormal(block.Center - this.Center) });
                    break;

                case BubbleWrapBlock block:
                    block.Break();
                    break;

                case LightningBreakerBox box:
                    if (player is not null)
                    {
                        float stamina = player.Stamina;
                        int dashes = player.Dashes;
                        box.OnDashCollide(player, Calc.FourWayNormal(box.Center - this.Center));
                        player.Dashes = dashes;
                        player.Stamina = stamina;
                    }
                    break;
            };
        }
    }

	public static class Hooks
    {
        public static void Hook()
        {
            On.Celeste.Puffer.Explode += Puffer_Explode;
        }

        public static void Unhook()
        {
            On.Celeste.Puffer.Explode -= Puffer_Explode;
        }

		private static void Puffer_Explode(On.Celeste.Puffer.orig_Explode orig, Puffer self)
		{
			if (self is ChainPuffer chain_puffer) {
				chain_puffer.Explode();
			} else {
				orig(self);
			}
		}
	}
	
	public override void Update()
	{
		base.Update();
		eyeSpin = Calc.Approach(eyeSpin, 0f, Engine.DeltaTime * 1.5f);
		scale = Calc.Approach(scale, Vector2.One, 1f * Engine.DeltaTime);
		if (cannotHitTimer > 0f)
		{
			cannotHitTimer -= Engine.DeltaTime;
		}
		if (state != States.Gone && cantExplodeTimer > 0f)
		{
			cantExplodeTimer -= Engine.DeltaTime;
		}
		if (alertTimer > 0f)
		{
			alertTimer -= Engine.DeltaTime;
		}
		Player entity = base.Scene.Tracker.GetEntity<Player>();
		if (entity == null)
		{
			playerAliveFade = Calc.Approach(playerAliveFade, 0f, 1f * Engine.DeltaTime);
		}
		else
		{
			playerAliveFade = Calc.Approach(playerAliveFade, 1f, 1f * Engine.DeltaTime);
			lastPlayerPos = entity.Center;
		}
		switch (state)
		{
		case States.Idle:
		{
			if (Position != lastSinePosition)
			{
				anchorPosition += Position - lastSinePosition;
			}
			Vector2 vector = anchorPosition + new Vector2(idleSine.Value * 3f, idleSine.ValueOverTwo * 2f);
			MoveToX(vector.X);
			MoveToY(vector.Y);
			lastSinePosition = Position;
			if (ProximityExplodeCheck())
			{
				Explode();
				GotoGone();
				
				break;
			}
			if (chainExplode) {
				if (chainTimer > 0f) {
                    chainTimer -= Engine.DeltaTime;
                } 
				else if (chainTimer <= 0f) {
					chainTimer = ChainExplosionDelay;
					chainExplode = false;
					Explode();
					GotoGone();
					break;
				}
			}
			if (AlertedCheck())
			{
				Alert(restart: false, playSfx: true);
			}
			else if (sprite.CurrentAnimationID == "alerted" && alertTimer <= 0f)
			{
				Audio.Play("event:/new_content/game/10_farewell/puffer_shrink", Position);
				sprite.Play("unalert");
			}
			{
				foreach (PufferCollider component in base.Scene.Tracker.GetComponents<PufferCollider>())
				{
					component.Check(this);
				}
				break;
			}
		}
		case States.Hit:
			lastSpeedPosition = Position;
			MoveH(hitSpeed.X * Engine.DeltaTime, onCollideH);
			MoveV(hitSpeed.Y * Engine.DeltaTime, OnCollideV);
			anchorPosition = Position;
			hitSpeed.X = Calc.Approach(hitSpeed.X, 0f, 150f * Engine.DeltaTime);
			hitSpeed = Calc.Approach(hitSpeed, Vector2.Zero, 320f * Engine.DeltaTime);
			if (ProximityExplodeCheck())
			{
				Explode();
				GotoGone();
				break;
			}
			if (chainExplode) {
				if (chainTimer > 0f) {
                    chainTimer -= Engine.DeltaTime;
                } 
				else if (chainTimer <= 0f) {
					chainTimer = ChainExplosionDelay;
					chainExplode = false;
					Explode();
					GotoGone();
					break;
				}
			}
			if (base.Top >= (float)(SceneAs<Level>().Bounds.Bottom + 5))
			{
				sprite.Play("hidden");
				GotoGone();
				break;
			}
			foreach (PufferCollider component2 in base.Scene.Tracker.GetComponents<PufferCollider>())
			{
				component2.Check(this);
			}
			if (hitSpeed == Vector2.Zero)
			{
				ZeroRemainderX();
				ZeroRemainderY();
				GotoIdle();
			}
			break;
		case States.Gone:
		{
			float num = goneTimer;
			goneTimer -= Engine.DeltaTime;
			if (goneTimer <= 0.5f)
			{
				if (num > 0.5f && returnCurve.GetLengthParametric(8) > 8f)
				{
					Audio.Play("event:/new_content/game/10_farewell/puffer_return", Position);
				}
				Position = returnCurve.GetPoint(Ease.CubeInOut(Calc.ClampedMap(goneTimer, 0.5f, 0f)));
			}
			if (goneTimer <= 0f)
			{
				Visible = (Collidable = true);
				GotoIdle();
			}
			break;
		}
		}
		
	}
}

	