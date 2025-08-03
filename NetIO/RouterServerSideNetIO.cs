using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using RainMeadow.Shared;

namespace RainMeadow.ServerHost {

    public class RouterServerSideNetIO : NonSteamNetIO {

        public BasicOnlinePlayer serverPlayer;
        public RouterServerSideNetIO(): base() {
            NetIOPlatform.mePlayer = new RouterPlayerId(0xffff_ffff_ffff_ffff) {
                endPoint = NetIOPlatform.BlackHole, // by definition we don't know our public IP
                name = "SERVER",
            };
            serverPlayer = new BasicOnlinePlayer(NetIOPlatform.mePlayer) {isMe = true};

            NetIOPlatform.PlatformUDPManager.OnPeerForgotten += (peer) => {
                LobbyServer.RemoveContactPlayer(peer);
            };
        }

        public override BasicOnlinePlayer? GetPlayerFromEndPoint(IPEndPoint iPEndPoint) {
            BasicOnlinePlayer? player = LobbyServer.GetContactPlayer(iPEndPoint, true);
            if (player is BasicOnlinePlayer plr) {
                return plr;
            } else {
                RainMeadow.Error("Routed player not found! Cannot instantiate new one without heads-up");
                return null;
            }
        }

        public override bool IsActive() {
            if (NetIOPlatform.PlatformUDPManager is null) {
                RainMeadow.Error("Cannot perform action without a functionning UDPPeerManager");
                return false;
            }
            return true;
        }

        public override void ProcessPacket(Packet packet, BasicOnlinePlayer player) {
            PacketProcessing.ProcessPacketForRouter(packet, player);
        }

        public void Mainloop() {
            while (true) {
                Update();
                Thread.Sleep(20);
            }
        }
    }
}
