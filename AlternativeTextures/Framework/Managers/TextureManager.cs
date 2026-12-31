using AlternativeTextures.Framework.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AlternativeTextures.Framework.Managers
{
    internal class TextureManager
    {
        public readonly Texture2D ErrorTexture;

        private IMonitor _monitor;
        private IModHelper _helper;
        private readonly OrderedTextureRegistry<AlternativeTextureModel> _registry;
        private readonly RenderLookupCache<AlternativeTextureModel> _renderLookup;
        private List<string> _textureNames;
        private Dictionary<string, Texture2D> _tokenToTextures;
        private Dictionary<string, TokenModel> _tokenToModel;

        private string _variationRegexPattern = @"AlternativeTextures\/Textures\/.*(?<variation>\d+)$";

        public TextureManager(IMonitor monitor, IModHelper helper)
        {
            _monitor = monitor;
            _helper = helper;
            _registry = new OrderedTextureRegistry<AlternativeTextureModel>();
            _renderLookup = new RenderLookupCache<AlternativeTextureModel>(_registry.Find);
            _textureNames = new List<string>();
            _tokenToTextures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            _tokenToModel = new Dictionary<string, TokenModel>(StringComparer.OrdinalIgnoreCase);

            ErrorTexture = new Texture2D(Game1.graphics.GraphicsDevice, 16, 16);
            Color[] data = new Color[16 * 16];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Color.White;
            }
            ErrorTexture.SetData(data);
        }

        public void AddAlternativeTexture(AlternativeTextureModel model)
        {
            _registry.Add(model, model.GetId(), model.GetNameWithSeason(), model.IsUsingItemId());
            _renderLookup.InvalidateModels();

            RegisterTokens(model);
        }

        public void RegisterTokens(AlternativeTextureModel textureModel)
        {
            // Register for Content Patcher
            var token = $"{AlternativeTextures.TEXTURE_TOKEN_HEADER}{textureModel.GetTokenId()}";
            _tokenToModel[token] = new TokenModel() { Id = token, AlternativeTexture = textureModel };

            _textureNames.Add(textureModel.GetTokenId());
            foreach (int variation in textureModel.Textures.Keys)
            {
                _textureNames.Add(textureModel.GetTokenId(variation));

                token = $"{AlternativeTextures.TEXTURE_TOKEN_HEADER}{textureModel.GetTokenId(variation)}";
                _tokenToModel[token] = new TokenModel() { Id = token, Variation = variation, AlternativeTexture = textureModel };
            }
        }

        public List<AlternativeTextureModel> GetAllTextures()
        {
            return _registry.Snapshot();
        }

        public List<string> GetValidTextureNames()
        {
            return _registry.SnapshotIds();
        }

        public List<string> GetValidTextureNamesWithSeason()
        {
            return _textureNames;
        }

        public bool DoesObjectHaveAlternativeTexture(string objectName, bool isItemId = false)
        {
            return _registry.HasName(objectName, isItemId);
        }

        public bool DoesObjectHaveAlternativeTextureById(string objectId)
        {
            return _registry.HasId(objectId);
        }

        public AlternativeTextureModel GetRandomTextureModel(string objectName)
        {
            return _registry.RandomByName(objectName, Game1.random);
        }

        public AlternativeTextureModel GetSpecificTextureModel(string textureId)
        {
            return AlternativeTextures.modConfig?.EnableOptimizedRenderResolution != false
                ? _renderLookup.Resolve(textureId)
                : _registry.Find(textureId);
        }

        internal int ParseRenderVariation(string raw)
        {
            return AlternativeTextures.modConfig?.EnableOptimizedRenderResolution != false
                ? _renderLookup.ParseVariation(raw)
                : Int32.Parse(raw);
        }

        public List<AlternativeTextureModel> GetAvailableTextureModels(string modelName, Season season)
        {
            string modelNameWithSeason = string.Concat(modelName, "_", season);

            var result = new List<AlternativeTextureModel>();
            _registry.AppendAvailable(result, modelName, modelNameWithSeason, usesItemId: false);
            return result;
        }

        public List<AlternativeTextureModel> GetAvailableTextureModels(string itemId, string modelName, Season season)
        {
            List<AlternativeTextureModel> textureModels = GetAvailableTextureModels(modelName, season);

            string itemIdWithSeason = string.Concat(itemId, "_", season);
            _registry.AppendAvailable(textureModels, itemId, itemIdWithSeason, usesItemId: true);
            return textureModels;
        }

        public int GetVariationFromToken(string token)
        {
            var regex = new Regex(_variationRegexPattern);
            foreach (Match match in regex.Matches(token))
            {
                if (Int32.TryParse(match.Groups["variation"].ToString(), out int variation))
                {
                    // Alert on failure
                    return variation;
                }
            }

            return 0;
        }

        public Texture2D GetTextureByToken(string token)
        {
            if (String.IsNullOrEmpty(token) || _tokenToTextures.ContainsKey(token) is false)
            {
                return null;
            }

            return _tokenToTextures[token];
        }

        public TokenModel GetModelByToken(string token)
        {
            if (String.IsNullOrEmpty(token) || _tokenToModel.ContainsKey(token) is false)
            {
                return null;
            }

            return _tokenToModel[token];
        }

        public void UpdateTokenCache(string token)
        {
            _tokenToTextures[token] = _helper.GameContent.Load<Texture2D>(token);
        }

        public void UpdateTexture(string token, Texture2D texture)
        {
            if (String.IsNullOrEmpty(token) || _tokenToModel.ContainsKey(token) is false)
            {
                return;
            }

            var tokenModel = _tokenToModel[token];
            var model = tokenModel.AlternativeTexture;
            if (!_registry.IsCurrent(model, model.GetId()))
            {
                _monitor.LogOnce($"Ignoring stale Alternative Textures token after model replacement: {token}", LogLevel.Warn);
                return;
            }
            model.Textures[tokenModel.Variation] = texture;
        }
    }
}
