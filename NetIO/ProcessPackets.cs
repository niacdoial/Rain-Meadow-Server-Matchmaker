using System;
using RainMeadow.Shared;

namespace RainMeadow.ServerHost {
    class PacketProcessing {
        public static void ProcessPacketForRouter(Packet packet, BasicOnlinePlayer player) {
            switch (packet.type) {
                // most common first (if switch is closer to a bunch of "if"s than a lookup table like in C)
                case Packet.Type.Session: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.ChatMessage: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.SessionEnd: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.LANModifyPlayerList: RainMeadow.Error("Cannot receive LAN packet in router mode"); break;
                case Packet.Type.LANAcceptJoin: RainMeadow.Error("Cannot receive LAN packet in router mode"); break;
                case Packet.Type.LANRequestJoin: RainMeadow.Error("Cannot receive LAN packet in router mode"); break;
                case Packet.Type.LANRequestLobby: RainMeadow.Error("Cannot receive LAN packet in router mode"); break;
                case Packet.Type.LANInformLobby: RainMeadow.Error("Cannot receive LAN packet in router mode"); break;
                case Packet.Type.RouterModifyPlayerList: ProcessPlayerModifyRouter((RouterModifyPlayerListPacket)packet); break;
                case Packet.Type.RouterAcceptJoin: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.RouterRequestJoinToServer: ProcessRequestJoinToServerRouter((RouterRequestJoinToServerPacket)packet); break;
                case Packet.Type.RouterRequestJoin: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.RouterRequestLobby: ProcessRequestLobbyRouter((RouterRequestLobbyPacket)packet); break;
                case Packet.Type.RouterInformLobby: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.RouterPublishLobby: ProcessPublishLobbyRouter((RouterPublishLobbyPacket)packet); break;
                case Packet.Type.RouterAcceptPublish: RainMeadow.Error("Cannot process this packet server-side"); break;
                case Packet.Type.RouterGenericFailure: RainMeadow.Error("Cannot process this packet server-side"); break;
                default: RainMeadow.Error("Unknown packet type: " + packet.type.ToString()); break;
            };
        }

        static void ProcessPlayerModifyRouter(RouterModifyPlayerListPacket packet) {
            if ((RouterPlayerId)packet.processingPlayer.id != (RouterPlayerId)LobbyServer.lobby.host) {
                RainMeadow.Error("received RouterModifyPlayerListPacket from wrong source...");
                RainMeadow.Debug("lobby host: %" + ((RouterPlayerId)LobbyServer.lobby.host).RoutingId.ToString());
                RainMeadow.Debug("processing: %" + ((RouterPlayerId)packet.processingPlayer.id).RoutingId.ToString());
                return;
            }
            switch (packet.modifyOperation)
            {
                case ModifyPlayerListPacketOperation.Add:
                    RainMeadow.Debug("Adding players...\n\t" + string.Join<RouterPlayerId>("\n\t", packet.players));
                    for (int i = 0; i < packet.players.Length; i++) {
                        LobbyServer.lobbyPlayers.Add(new BasicOnlinePlayer(packet.players[i]));
                    }
                    break;

                case ModifyPlayerListPacketOperation.Remove:
                    RainMeadow.Debug("Removing players...\n\t" + string.Join<RouterPlayerId>("\n\t", packet.players));
                    for (int i = 0; i < packet.players.Length; i++) {
                        BasicOnlinePlayer? player = LobbyServer.GetLobbyPlayer(packet.players[i]);
                        if (player is BasicOnlinePlayer plr) {
                            LobbyServer.lobbyPlayers.Remove(plr);  // TODO: manage owner rotation
                        }
                    }
                    break;
            }
        }
        static void ProcessRequestJoinToServerRouter(RouterRequestJoinToServerPacket packet) {
            RouterModifyPlayerListPacket ret_packet = new RouterModifyPlayerListPacket(
                ModifyPlayerListPacketOperation.Add,
                LobbyServer.lobbyPlayers.ToArray()
            );
            LobbyServer.netIo.SendP2P(packet.processingPlayer, ret_packet, NetIO.SendType.Reliable);
            ret_packet = new RouterModifyPlayerListPacket(
                ModifyPlayerListPacketOperation.Add,
                new BasicOnlinePlayer[] {packet.processingPlayer}
            );
            LobbyServer.netIo.SendP2P(
                LobbyServer.GetLobbyPlayer((RouterPlayerId)LobbyServer.lobby.host),
                ret_packet,
                NetIO.SendType.Reliable
            );
        }

        static void ProcessRequestLobbyRouter(RouterRequestLobbyPacket packet) {
            // TODO: use version string
            if (false) { //(UDPPeerManager.isEndpointLocal(((RouterPlayerId)processingPlayer.id).endPoint)) {
                LobbyServer.netIo.SendP2P(
                    packet.processingPlayer,
                    new RouterGenericFailurePacket("Cannot route players with local-network addresses!"),
                    NetIO.SendType.Reliable
                );
            } else {
                if (LobbyServer.lobby != null) {
                    LobbyServer.netIo.SendP2P(packet.processingPlayer, new RouterInformLobbyPacket(
                        (RouterPlayerId)LobbyServer.lobby.host,
                        (ulong)1,
                        LobbyServer.maxPlayers,
                        LobbyServer.lobby.name,
                        LobbyServer.lobby.hasPassword,
                        LobbyServer.lobby.mode,
                        LobbyServer.lobbyPlayers.Count,
                        LobbyServer.lobby.requiredMods,
                        LobbyServer.lobby.bannedMods
                    ), NetIO.SendType.Reliable);
                } else {
                    LobbyServer.netIo.SendAcknoledgement(packet.processingPlayer);
                }
            }
        }
        static void ProcessPublishLobbyRouter(RouterPublishLobbyPacket packet) {
            if (false) { //(UDPPeerManager.isEndpointLocal(((RouterPlayerId)processingPlayer.id).endPoint)) {
                LobbyServer.netIo.SendP2P(
                    packet.processingPlayer,
                    new RouterGenericFailurePacket("Cannot route players with local-network addresses!"),
                    NetIO.SendType.Reliable
                );
            } else {
                if (packet.hostRoutingId != ((RouterPlayerId)packet.processingPlayer.id).RoutingId) {
                    RainMeadow.Error(
                        "Player %" + ((RouterPlayerId)packet.processingPlayer.id).RoutingId.ToString() +
                        " decided to advertise lobby by player %" + packet.hostRoutingId.ToString()
                    );
                    return;
                }
                packet.hostEndPoint = ((RouterPlayerId)packet.processingPlayer.id).endPoint; // fixing what the host doesn't know
                LobbyServer.maxPlayers = packet.maxplayers;
                LobbyServer.lobbyPlayers.Add(packet.processingPlayer);
                LobbyServer.lobby = packet.MakeLobbyInfo();
                LobbyServer.netIo.SendP2P(
                    packet.processingPlayer,
                    new RouterAcceptPublishPacket((ulong)1),
                    NetIO.SendType.Reliable
                );
            }
        }

        // static void ProcessSession(SessionPacket packet) {}
        // static void ProcessChatMessage(ChatMessagePacket packet) {}
        // static void ProcessSessionEnd(SessionEndPacket packet),
        // static void ProcessPlayerModifyLAN(LANModifyPlayerListPacket packet),
        // static void ProcessAcceptJoinLAN(LANAcceptJoinPacket packet),
        // static void ProcessRequestJoinLAN(LANRequestJoinPacket packet),
        // static void ProcessRequestLobbyLAN(LANRequestLobbyPacket packet),
        // static void ProcessInformLobbyLA(LANInformLobbyPacket packet),
        // static void ProcessPlayerModifyRouter(RouterModifyPlayerListPacket packet),
        // static void ProcessAcceptJoinRouter(RouterAcceptJoinPacket packet),
        // static void ProcessRequestJoinToServerRouter(RouterRequestJoinToServerPacket packet),
        // static void ProcessRequestJoinRouter(RouterRequestJoinPacket packet),
        // static void ProcessRequestLobbyRouter(RouterRequestLobbyPacket packet),
        // static void ProcessInformLobbyRouter(RouterInformLobbyPacket packet),
        // static void ProcessPublishLobbyRouter(RouterPublishLobbyPacket packet),
        // static void ProcessAcceptPublishRouter(RouterAcceptPublishPacket packet),
        // static void ProcessGenericFailureRouter(RouterGenericFailurePacket packet),
    }
}
