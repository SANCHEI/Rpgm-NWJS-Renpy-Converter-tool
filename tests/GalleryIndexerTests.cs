using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class GalleryIndexerTests
    {
        private GalleryFile MakeImageFile(string name, int? width = null, int? height = null)
        {
            return new GalleryFile
            {
                Name = name,
                Extension = ".png",
                Kind = FileKind.Image,
                Width = width ?? 0,
                Height = height ?? 0
            };
        }

        [TestMethod]
        public void IsSpriteLike_Null_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.IsSpriteLike(null));
        }

        [TestMethod]
        public void IsSpriteLike_NonImage_ReturnsFalse()
        {
            var file = new GalleryFile { Name = "test.mp4", Extension = ".mp4", Kind = FileKind.Video };
            Assert.IsFalse(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsSpriteLike_SpriteKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("sprite_hero.png", 64, 64);
            Assert.IsTrue(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsSpriteLike_CharacterKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("chara_01.png", 64, 64);
            Assert.IsTrue(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsSpriteLike_SmallImageNonUI_ReturnsFalse()
        {
            var file = MakeImageFile("icon_small.png", 32, 32);
            Assert.IsFalse(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsSpriteLike_LargeNonUIImage_ReturnsTrue()
        {
            var file = MakeImageFile("hero_sprite.png", 800, 600);
            Assert.IsTrue(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsSpriteLike_BackgroundKeyword_ReturnsFalse()
        {
            var file = MakeImageFile("background_cg.png", 1920, 1080);
            Assert.IsFalse(GalleryIndexer.IsSpriteLike(file));
        }

        [TestMethod]
        public void IsUiLike_Null_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.IsUiLike(null));
        }

        [TestMethod]
        public void IsUiLike_ButtonKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("button_ok.png", 100, 40);
            Assert.IsTrue(GalleryIndexer.IsUiLike(file));
        }

        [TestMethod]
        public void IsUiLike_IconKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("menu_icon.png", 24, 24);
            Assert.IsTrue(GalleryIndexer.IsUiLike(file));
        }

        [TestMethod]
        public void IsUiLike_SmallImage_ReturnsTrue()
        {
            var file = MakeImageFile("small_element.png", 100, 100);
            Assert.IsTrue(GalleryIndexer.IsUiLike(file));
        }

        [TestMethod]
        public void IsUiLike_LargeImage_ReturnsFalse()
        {
            var file = MakeImageFile("large_element.png", 1000, 1000);
            Assert.IsFalse(GalleryIndexer.IsUiLike(file));
        }

        [TestMethod]
        public void IsBackgroundLike_Null_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.IsBackgroundLike(null));
        }

        [TestMethod]
        public void IsBackgroundLike_BackgroundKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("background_01.png", 1920, 1080);
            Assert.IsTrue(GalleryIndexer.IsBackgroundLike(file));
        }

        [TestMethod]
        public void IsBackgroundLike_CgKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("cg_scene.png", 1920, 1080);
            Assert.IsTrue(GalleryIndexer.IsBackgroundLike(file));
        }

        [TestMethod]
        public void IsBackgroundLike_LargeLandscapeImage_ReturnsTrue()
        {
            var file = MakeImageFile("scene.png", 1920, 1080);
            Assert.IsTrue(GalleryIndexer.IsBackgroundLike(file));
        }

        [TestMethod]
        public void IsBackgroundLike_SmallImage_ReturnsFalse()
        {
            var file = MakeImageFile("small.png", 100, 100);
            Assert.IsFalse(GalleryIndexer.IsBackgroundLike(file));
        }

        [TestMethod]
        public void IsAnimationLike_AnimationKeyword_ReturnsTrue()
        {
            var file = MakeImageFile("anim_01.png", 100, 100);
            Assert.IsTrue(GalleryIndexer.IsAnimationFrameLike(file));
        }

        [TestMethod]
        public void IsAnimationLike_TrailingDigits_ReturnsTrue()
        {
            var file = MakeImageFile("hero_walk01.png", 100, 100);
            Assert.IsTrue(GalleryIndexer.IsAnimationFrameLike(file));
        }

        [TestMethod]
        public void IsAnimationLike_NoAnimationKeyword_NoTrailingDigits_ReturnsFalse()
        {
            var file = MakeImageFile("hero.png", 100, 100);
            Assert.IsFalse(GalleryIndexer.IsAnimationFrameLike(file));
        }

        [TestMethod]
        public void IsPreviewable_Null_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.IsPreviewable(null));
        }

        [TestMethod]
        public void IsPreviewable_Image_ReturnsTrue()
        {
            var file = MakeImageFile("test.png", 100, 100);
            Assert.IsTrue(GalleryIndexer.IsPreviewable(file));
        }

        [TestMethod]
        public void IsPreviewable_Vector_ReturnsTrue()
        {
            var file = new GalleryFile { Name = "test.svg", Extension = ".svg", Kind = FileKind.Vector };
            Assert.IsTrue(GalleryIndexer.IsPreviewable(file));
        }

        [TestMethod]
        public void IsPreviewable_Video_ReturnsTrue()
        {
            var file = new GalleryFile { Name = "test.mp4", Extension = ".mp4", Kind = FileKind.Video };
            Assert.IsTrue(GalleryIndexer.IsPreviewable(file));
        }

        [TestMethod]
        public void IsPreviewable_Audio_ReturnsFalse()
        {
            var file = new GalleryFile { Name = "test.mp3", Extension = ".mp3", Kind = FileKind.Audio };
            Assert.IsFalse(GalleryIndexer.IsPreviewable(file));
        }

        [TestMethod]
        public void GuessAssetClass_Video_ReturnsVideo()
        {
            var file = new GalleryFile { Name = "test.mp4", Extension = ".mp4", Kind = FileKind.Video };
            Assert.AreEqual("Video", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_Audio_ReturnsAudio()
        {
            var file = new GalleryFile { Name = "test.mp3", Extension = ".mp3", Kind = FileKind.Audio };
            Assert.AreEqual("Audio", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_Vector_ReturnsVector()
        {
            var file = new GalleryFile { Name = "test.svg", Extension = ".svg", Kind = FileKind.Vector };
            Assert.AreEqual("Vector", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_BackgroundLike_ReturnsBackgroundCG()
        {
            var file = MakeImageFile("background.png", 1920, 1080);
            Assert.AreEqual("Background/CG", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_UiLike_ReturnsUi()
        {
            var file = MakeImageFile("button.png", 100, 40);
            Assert.AreEqual("UI", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_SpriteLike_ReturnsSprite()
        {
            var file = MakeImageFile("hero_sprite.png", 800, 600);
            Assert.AreEqual("Sprite", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_Image_ReturnsImage()
        {
            var file = MakeImageFile("photo.png", 1200, 400);
            Assert.AreEqual("Image", GalleryIndexer.GuessAssetClass(file));
        }

        [TestMethod]
        public void GuessAssetClass_Null_ReturnsEmptyString()
        {
            Assert.AreEqual("", GalleryIndexer.GuessAssetClass(null));
        }

        [TestMethod]
        public void HasDimensions_Null_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.HasDimensions(null));
        }

        [TestMethod]
        public void HasDimensions_ZeroDimensions_ReturnsFalse()
        {
            var file = MakeImageFile("test.png", 0, 0);
            Assert.IsFalse(GalleryIndexer.HasDimensions(file));
        }

        [TestMethod]
        public void HasDimensions_PositiveDimensions_ReturnsTrue()
        {
            var file = MakeImageFile("test.png", 100, 100);
            Assert.IsTrue(GalleryIndexer.HasDimensions(file));
        }

        [TestMethod]
        public void ContainsAny_NullValue_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.ContainsAny(null, "test"));
        }

        [TestMethod]
        public void ContainsAny_EmptyValue_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.ContainsAny("", "test"));
        }

        [TestMethod]
        public void ContainsAny_MatchingKeyword_ReturnsTrue()
        {
            Assert.IsTrue(GalleryIndexer.ContainsAny("background_cg.png", "background", "cg"));
        }

        [TestMethod]
        public void ContainsAny_NoMatchingKeyword_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.ContainsAny("hero.png", "background", "cg"));
        }

        [TestMethod]
        public void CountTrailingDigits_Null_ReturnsZero()
        {
            Assert.AreEqual(0, GalleryIndexer.CountTrailingDigits(null));
        }

        [TestMethod]
        public void CountTrailingDigits_Empty_ReturnsZero()
        {
            Assert.AreEqual(0, GalleryIndexer.CountTrailingDigits(""));
        }

        [TestMethod]
        public void CountTrailingDigits_NoDigits_ReturnsZero()
        {
            Assert.AreEqual(0, GalleryIndexer.CountTrailingDigits("hero"));
        }

        [TestMethod]
        public void CountTrailingDigits_TwoDigits_ReturnsTwo()
        {
            Assert.AreEqual(2, GalleryIndexer.CountTrailingDigits("hero01"));
        }

        [TestMethod]
        public void CountTrailingDigits_ThreeDigits_ReturnsThree()
        {
            Assert.AreEqual(3, GalleryIndexer.CountTrailingDigits("frame001"));
        }
    }
}
