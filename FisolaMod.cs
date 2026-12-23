using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.ModLoader;

namespace fisola
{
	// Please read https://github.com/tModLoader/tModLoader/wiki/Basic-tModLoader-Modding-Guide#mod-skeleton-contents for more information about the various files in a mod.
	public class FisolaMod : Mod
	{
		// 멀티플레이 메시지: 첫 바이트로 종류를 나눔 (Content/Net/FisolaNet.cs)
		public override void HandlePacket(BinaryReader reader, int whoAmI)
		{
			Content.Net.FisolaNet.Handle(reader, whoAmI);
		}
	}
}
