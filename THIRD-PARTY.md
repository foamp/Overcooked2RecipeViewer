# Third-party notices

The managed BC7 decoder is a C# port of bcdec v0.985 by Sergii Kudlai. The original implementation is available at https://github.com/iOrange/bcdec under the MIT license. Copyright (c) 2022 Sergii Kudlai.

The full MIT license accompanies the implementation in src/Extraction/TexturePixels.cs and is embedded in the DLL as the ThirdPartyNotice.BcdecLicense constant. Previous MIT project material retains its original license in LICENSE-MIT. The combined Mod source release is AGPL-3.0-only.

The managed UnityFS, SerializedFile and LZMA reader and local recipe extraction are implemented directly in this project. The release contains no Python runtime, game-owned resource image or game assembly. All game assets are read from the player's own installed game and cached locally.
