using UnityEngine;
using Unity.Networking.Transport;

public class NetworkHandler : MonoBehaviour
{
    [SerializeField] NetworkServer networkServer;
    public void Handle(NetworkConnection networkConnection, string msg)
    {
        string[] msgArray = msg.Split(',');

        switch (msgArray[0])
        {
            case "CreateAccount":
                string newUserName = msgArray[1];
                string newPassWord = msgArray[2];
                //networkServer.CreateAccount(userName, passWord);
                break;
            case "Login":
                string loginUserName = msgArray[1];
                string loginPassWord = msgArray[2];
                Debug.Log(loginUserName);
                Debug.Log(loginPassWord);
                //networkServer.Login(userName, passWord, networkConnection);
                break;
            
            case "JoinRoom":
                networkServer.roomLookup[msgArray[1]].Add(networkConnection);
                break;
            
            case "PlaySquare":
                string playedRoomName = msgArray[1];
                string squareChanged = msgArray[2];

                for (int i = 0; i < networkServer.roomLookup[playedRoomName].Count; i++)
                {
                    networkServer.SendMessageToClient($"ChangeSquare,{squareChanged}", networkServer.roomLookup[playedRoomName][i]);
                }

                networkServer.roomLookup[msgArray[1]].Add(networkConnection);
                break;
            case "SendMessage":
                string userName = networkServer.connectionToIDLookup[networkConnection];
                string sentRoomName = msgArray[1];
                string messageText = msgArray[2];

                for (int i = 0; i < networkServer.roomLookup[sentRoomName].Count; i++)
                {
                    networkServer.SendMessageToClient($"DisplayMesage,{userName}: {messageText}", networkServer.roomLookup[sentRoomName][i]);
                }
                break;
        }
    }
}
