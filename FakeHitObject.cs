using StorybrewCommon.Mapset;
using StorybrewCommon.Scripting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using OpenTK;
using OpenTK.Graphics;
using StorybrewCommon.Storyboarding;
using StorybrewCommon.Storyboarding.CommandValues;

namespace StorybrewScripts
{
    public class FakeHitObject : StoryboardObjectGenerator
    {
        [Configurable]
        public float CircleSize = 4;

        [Configurable]
        public float ApproachRate = 9;

        [Configurable]
        public float OverallDifficulty = 9;

        [Configurable]
        public int HitCircleOverlap = 6;

        [Configurable]
        public bool Hidden = false;

        [Configurable]
        public bool DrawTickAsCircle = true;

        [Configurable]
        public bool DrawLongSliders = true;

        [Configurable]
        public bool SliderBallTint = false;

        [Configurable]
        public bool SliderBorderOverride = true;

        private double circleRadius;
        private int hitWindow50;
        private static Color black = Color.FromArgb(255, 1, 5, 10);

        public static double MapDifficultyRange(double difficulty, double min, double mid, double max)
        {
            if (difficulty > 5)
                return mid + (max - mid) * (difficulty - 5) / 5;
            if (difficulty < 5)
                return mid - (mid - min) * (5 - difficulty) / 5;
            return mid;
        }

        public override void Generate()
        {
            circleRadius = (1.0 - 0.7 * (CircleSize - 5.0) / 5.0) / 2.0 * 128.0;
            hitWindow50 = (int)MapDifficultyRange(OverallDifficulty, 200, 150, 100);
            double kiaiStart = 0;
            bool isKiai = false;
            var kiais = new List<KeyValuePair<double, double>>();

            createSprites();

            foreach (var t in Beatmap.ControlPoints)
            {
                if (t.IsKiai && !isKiai)
                {
                    kiaiStart = t.Offset;
                    isKiai = true;
                }

                if (!t.IsKiai && isKiai)
                {
                    kiais.Add(new KeyValuePair<double, double>(kiaiStart, t.Offset));
                    isKiai = false;
                }
            }

            int kiai = 0;
            double lastEndTime = Beatmap.HitObjects.LastOrDefault()?.EndTime ?? 0;

            if (kiais.Count == 0)
            {
                kiais.Add(new KeyValuePair<double, double>(0, lastEndTime));
            }
            
            var currentKiai = kiais[0];
            var layer = GetLayer("BackgroundCover");
            var bgLayer = GetLayer("Background");
            
            var bg = bgLayer.CreateSprite("sb/pixel.png");
            bg.ScaleVec(0, OsuHitObject.WidescreenStoryboardSize);
            bg.Color(0, 0, 0, 0);
            bg.Fade(0, 1);
            var bgOverlay = layer.CreateSprite("sb/pixel.png");
            bgOverlay.ScaleVec(currentKiai.Key, OsuHitObject.WidescreenStoryboardSize);
            bgOverlay.Color(currentKiai.Key, 0, 0, 0);

            foreach (var k in kiais)
            {
                bgOverlay.Fade(OsbEasing.In, k.Key - 1600, k.Key - 1300, 0, 1);
                bg.Fade(k.Key, 0);
                bg.Fade(k.Value - 300, 1);
                bgOverlay.Fade(k.Value - 300, k.Value, 1, 0);
            }

            bg.Fade(lastEndTime + 500, 1);
            
            foreach (var h in Beatmap.HitObjects)
            {
                if (h.StartTime + 1600 < currentKiai.Key)
                    continue;
                if (h.StartTime > currentKiai.Value)
                {
                    if (kiai < kiais.Count - 1)
                        currentKiai = kiais[++kiai];

                    continue;
                }

                if (h is OsuSlider slider)
                {
                    drawSlider(slider);
                }
                else  if (h is OsuCircle)
                {
                    addCircle(h);
                }
            }
        }

        private void createSprites()
        {
            string path = Path.Combine(MapsetPath, "sb", "pixel.png");
            Directory.CreateDirectory(Path.Combine(MapsetPath, "sb"));
            delete(path);

            
            using var bmp = new Bitmap(1, 1);
            using var gfx = Graphics.FromImage(bmp);
            var brush = Brushes.White;
            using var pen = new Pen(brush, 1);
            gfx.DrawRectangle(pen, 0, 0, 1, 1);
            bmp.Save(path, ImageFormat.Png);
/*
            path = Path.Combine(MapsetPath, "sb", "circle.png");
            delete(path);

            using var bmp2 = new Bitmap(128, 128);
            using var gfx2 = Graphics.FromImage(bmp2);
            gfx2.SmoothingMode = SmoothingMode.HighQuality;
            gfx2.CompositingQuality = CompositingQuality.HighQuality;
            gfx2.FillEllipse(brush, 0, 0, 128, 128);
            bmp2.Save(path, ImageFormat.Png);

            path = Path.Combine(MapsetPath, "sb", "circleborder.png");
            delete(path);

            using var bmp3 = new Bitmap(128, 128);
            using var gfx3 = Graphics.FromImage(bmp3);
            gfx3.SmoothingMode = SmoothingMode.HighQuality;
            gfx3.CompositingQuality = CompositingQuality.HighQuality;
            using var outlinePen = new Pen(brush, 5);
            outlinePen.Alignment = PenAlignment.Inset;
            gfx3.DrawEllipse(outlinePen, 0, 0, 128, 128);
            bmp3.Save(path, ImageFormat.Png);*/
        }

        private static void delete(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        static double Look(Vector2 vector, Vector2 vector2)
        {
            Vector2 subVector = vector2 - vector;
            return Math.Atan2(subVector.Y, subVector.X) - Math.Atan2(Vector2.UnitX.Y, Vector2.UnitX.X);
        }

        private void drawSlider(OsuSlider slider)
        {
            var timing = Beatmap.GetTimingPointAt((int)slider.StartTime);
            var beatLength = timing.BeatDuration;
            bool generateTicks = !double.IsNaN(beatLength);
            double preEmpt = Beatmap.GetDifficultyRange(ApproachRate, 1800, 1200, 450);
            double time = slider.StartTime;
            double lastTickTime = Math.Max(slider.StartTime + (slider.EndTime - slider.StartTime) / 2, slider.EndTime - 36);
            var layer = GetLayer("MainObjects");
            var pathLayer = GetLayer("SliderPath");
            var follow = layer.CreateSprite("sliderb.png", OsbOrigin.Centre, slider.Position);

            double scale = circleRadius / 125;
            follow.Fade(time, time + preEmpt * 0.3, 0, 0.6);
            follow.Scale(time, scale);

            if (SliderBallTint)
                follow.Color(time, slider.Color);

            var points = new List<KeyValuePair<double, Vector2>>();

            int tickCount = (int)Math.Floor(slider.TravelDurationBeats * Beatmap.SliderTickRate);
            double tickTime = beatLength * Beatmap.SliderTickRate;
            var pos = slider.Position;
            addCircle(time, slider.Color, pos + slider.StackOffset, slider.ComboIndex);
            points.Add(new KeyValuePair<double, Vector2>(time, pos));

            if (slider.RepeatCount > 0)
            {
                for (int i = 0; i < slider.RepeatCount; i++)
                {
                    double thisTravelStart = slider.TravelDuration * (i + 1);
                    var reversePos = slider.PositionAtTime(time + thisTravelStart);

                    if (slider.TravelDuration < tickTime)
                    {
                        if (DrawTickAsCircle)
                            addCircle(time + thisTravelStart, slider.Color, reversePos, null);
                        points.Add(new KeyValuePair<double, Vector2>(time + thisTravelStart, reversePos));
                    }

                    double angle = Look(slider.PositionAtTime(time + thisTravelStart - beatLength), slider.PositionAtTime(time + thisTravelStart));
                    var reverseSprite = layer.CreateSprite("reversearrow.png", OsbOrigin.Centre, reversePos);
                    reverseSprite.Scale(time, scale);
                    reverseSprite.Rotate(time, Math.PI + angle);
                    if (i < 2)
                        reverseSprite.Fade(OsbEasing.In, time - preEmpt, time + thisTravelStart, 0, 1);
                    else reverseSprite.Fade(OsbEasing.Out, time + slider.TravelDuration * (i - 2), time + thisTravelStart, 0, 1);
                }
            }

            int preEmptSliderComplete = (int)(preEmpt * (float)2 / 3);

            if (tickCount > 1)
            {
               for (time += tickTime; time < slider.EndTime; time += tickTime)
               {
                   int newTravelCount = (int)((time - slider.StartTime) / slider.TravelDuration);
                   int reverseStartTime = (int)(slider.StartTime + newTravelCount * slider.TravelDuration);
                   pos = slider.PositionAtTime(time);
                   points.Add(new KeyValuePair<double, Vector2>(time, pos));

                   if (DrawTickAsCircle)
                   {
                       addCircle(time, slider.Color, pos, null);
                   }
                   else
                   {
                       var point = layer.CreateSprite("sliderscorepoint.png", OsbOrigin.Centre, pos);

                       if (newTravelCount == 0)
                       {
                           int startTime = (int)((time - slider.StartTime) / 2 + slider.StartTime - preEmptSliderComplete);
                           int endTime = startTime + 150;
                           point.Fade(startTime, endTime, 0, 1);
                           if (Hidden)
                               point.Fade(Math.Max(endTime, time - 1000), time, 1, 0);
                           point.Scale(startTime, endTime,  scale * 0.5, scale * 1.2);
                           point.Scale(OsbEasing.Out, endTime, endTime + 150, scale * 1.2, scale);
                       }
                       else
                       {
                           int displayStartTime = (int)(reverseStartTime + (time - reverseStartTime) / 2);

                           point.Fade(displayStartTime - 200, displayStartTime, 0, 1);
                           if (Hidden)
                               point.Fade(Math.Max(displayStartTime, time - 1000), time, 1, 0);
                           point.Scale(displayStartTime - 200, displayStartTime - 50, scale * 0.5, scale * 1.2);
                           point.Scale(OsbEasing.Out, displayStartTime - 50, displayStartTime + 150, scale * 1.2, scale);
                       }
                    
                       point.Fade(time, time, 0, 0);
                   }
               } 
            }

            var secondLastTickPos = points[^1].Value;
            var lastTickPos = slider.PositionAtTime(lastTickTime);

            if (DrawTickAsCircle && Distance(secondLastTickPos, lastTickPos) > circleRadius)
            {
                addCircle(lastTickTime, slider.Color, lastTickPos, null);
            }
            points.Add(new KeyValuePair<double, Vector2>(lastTickTime, lastTickPos));

            if (points.Count > 1)
            {
                time = slider.StartTime;
                pos = slider.Position;
                
                for (int j = 1; j < points.Count; j++)
                {
                    var startPoint = points[j - 1];
                    var endPoint = points[j];

                    for (double t = startPoint.Key; t < endPoint.Key; t += 16)
                    {
                        follow.Move(startPoint.Key, endPoint.Key, startPoint.Value, endPoint.Value);
                    }
                }

                if (points.Count == 2 || DrawLongSliders)
                {
                    for (int j = 1; j < points.Count; j++)
                    {
                        var startPoint = points[j - 1];
                        var endPoint = points[j];
                        double deltaTime = Math.Max(4, endPoint.Key - startPoint.Key);
                        var deltaPos = endPoint.Value - startPoint.Value;
                        float deltaLength = deltaPos.Length;
                        float stepLength = deltaLength / (float)deltaTime;
                        double stepTime =  circleRadius / 8 / stepLength;
                        var stepPos = deltaPos / (float)deltaTime * (float)stepTime;
                        
                        for (double t = startPoint.Key; t < endPoint.Key; t += stepTime)
                        {
                            var p = pathLayer.CreateSprite("sb/circleborder.png", OsbOrigin.Centre, pos);
                            p.Scale(time - preEmpt, circleRadius / 75);
                            p.Fade(OsbEasing.In, time - preEmpt, time - preEmpt * 0.3, 0, 1);
                            p.Color(time, SliderBorderOverride ? Color4.White : slider.Color);
                            p.Fade(OsbEasing.In, lastTickTime, lastTickTime + preEmpt * 0.3, 1, 0);
                            pos += stepPos;
                        }
                    }

                    pos = slider.Position;

                    for (int j = 1; j < points.Count; j++)
                    { 
                        var startPoint = points[j - 1];
                        var endPoint = points[j];
                        double deltaTime = Math.Max(4, endPoint.Key - startPoint.Key);
                        var deltaPos = endPoint.Value - startPoint.Value;
                        float deltaLength = deltaPos.Length;
                        float stepLength = deltaLength / (float)deltaTime;
                        double stepTime =  circleRadius / 8 / stepLength;
                        var stepPos = deltaPos / (float)deltaTime * (float)stepTime;

                        for (double t = startPoint.Key; t < endPoint.Key; t += stepTime)
                        {
                            var p = pathLayer.CreateSprite("sb/circle.png", OsbOrigin.Centre, pos);
                            p.Scale(time - preEmpt, (circleRadius - 10) / 75);
                            p.Fade(OsbEasing.In, time - preEmpt, time - preEmpt * 0.3, 0, 1);
                            p.Color(time, black);
                            p.Fade(OsbEasing.In, lastTickTime, lastTickTime + preEmpt * 0.3, 1, 0);
                            pos += stepPos;
                        }
                    }
                }
            }
            
            follow.Fade(OsbEasing.In, lastTickTime, lastTickTime + preEmpt * 0.3, 1, 0);
            //follow.Scale(lastTickTime, lastTickTime + preEmpt, 0.8, 1);
        }

        private void addCircle(OsuHitObject h)
        {
            if (h is OsuSpinner)
                return;
            
            addCircle(h.StartTime, h.Color, h.Position + h.StackOffset, h.ComboIndex);
        }
        
        public static float Distance(Vector2 v1, Vector2 v2)
        {
            float dx = v2.X - v1.X;
            float dy = v2.Y - v1.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private void addCircle(double time, CommandColor color, CommandPosition pos, int? num, bool? hidden = null, string spriteName = "hitcircle")
        {
            hidden ??= Hidden;
            double preEmpt = Beatmap.GetDifficultyRange(ApproachRate, 1800, 1200, 450);
            double scale = circleRadius / 125;
            const int fadeOut = 240;
            bool isCircle = spriteName == "hitcircle";

            var layer = GetLayer("MainObjects");
            var sprite = layer.CreateSprite($"{spriteName}.png", OsbOrigin.Centre, pos);
            var spriteOverlay = num.HasValue ? layer.CreateSprite("hitcircleoverlay.png", OsbOrigin.Centre, pos) : null;
            OsbSprite spriteText = null;
            OsbSprite spriteTextTens = null;

            if (num.HasValue)
            {
                int tens = Math.DivRem(num.Value, 10, out int ones);

                if (tens > 0)
                {                                                                       
                    var offset = pos - new CommandPosition(HitCircleOverlap, 0);
                    spriteText = layer.CreateSprite($"default-{ones}.png", OsbOrigin.Centre, offset);
                    spriteTextTens = layer.CreateSprite($"default-{tens}.png", OsbOrigin.Centre, offset);
                }
                else
                {
                    spriteText = layer.CreateSprite($"default-{num}.png", OsbOrigin.Centre, pos);
                }
            }

            double visibleTime = time - preEmpt;
            double fadeInTime;
            double fadeOutTime = time + fadeOut;

            if (hidden.GetValueOrDefault())
            {
                fadeInTime = time - (int)(preEmpt * 0.6);
                sprite.Fade(visibleTime, fadeInTime, 0, 1);
                spriteOverlay?.Fade(visibleTime, fadeInTime, 0, 1);
                spriteText?.Fade(visibleTime, fadeInTime, 0, 1);
                spriteTextTens?.Fade(visibleTime, fadeInTime, 0, 1);

                //Disarm
                sprite.Fade(time - (int)preEmpt * 0.6, time - (int)preEmpt * 0.3, 1, 0);
                spriteOverlay?.Fade(time - (int)preEmpt * 0.6, time - (int)preEmpt * 0.3, 1, 0);
                spriteText?.Fade(time - (int)preEmpt * 0.6, time - (int)preEmpt * 0.3, 1, 0);
                spriteTextTens?.Fade(time - (int)preEmpt * 0.6, time - (int)preEmpt * 0.3, 1, 0);
            }
            else
            {
                fadeInTime = Math.Min(time, visibleTime + 800);

                if (isCircle)
                {
                    var approachCircle = layer.CreateSprite("approachcircle.png", OsbOrigin.Centre, pos);
                    approachCircle.Color(visibleTime, color);
                    approachCircle.Scale(visibleTime, scale * 4);
                    approachCircle.Fade(visibleTime, fadeInTime, 0, 0.9);
                    approachCircle.Scale(visibleTime, time, scale * 4, scale);
                    approachCircle.Fade(time, 0);
                }

                // Arm
                //sprite.StartTriggerGroup("HitSound", visibleTime, fadeInTime);
                //spriteOverlay?.StartTriggerGroup("HitSound", visibleTime, fadeInTime);
                //?.StartTriggerGroup("HitSound", visibleTime, fadeInTime);

                spriteOverlay?.Fade(visibleTime, fadeInTime, 0, 1);
                spriteOverlay?.Scale(OsbEasing.Out, time, fadeOutTime, scale, 1.4 * scale);
                spriteOverlay?.Fade(time, fadeOutTime, 1, 0);
                if (isCircle)
                    sprite.Scale(OsbEasing.Out, time, fadeOutTime, scale, 1.4 * scale);
                sprite.Fade(time, isCircle ? fadeOutTime : time, 1, 0);

                //sprite.EndGroup();
                //spriteOverlay?.EndGroup();
                //spriteText?.EndGroup();

                sprite.Fade(visibleTime, fadeInTime, 0, 1);

                spriteText?.Fade(visibleTime, fadeInTime, 0, 1);
                spriteTextTens?.Fade(visibleTime, fadeInTime, 0, 1);
            }

            if (isCircle)
                sprite.Color(visibleTime, color);

            sprite.Scale(visibleTime, scale);

            spriteOverlay?.Scale(visibleTime, scale);

            spriteText?.Scale(visibleTime, 0.45);
            spriteText?.Fade(time, time + 60, 1, 0);
            spriteTextTens?.Scale(visibleTime, 0.45);
            spriteTextTens?.Fade(time, time + 60, 1, 0);
        }
    }
}
